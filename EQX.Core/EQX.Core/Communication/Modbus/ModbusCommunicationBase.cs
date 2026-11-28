using log4net;
using NModbus;
using System.Collections.Concurrent;

namespace EQX.Core.Communication.Modbus
{
    /// <summary>
    /// One Modbus bus (a COM port or a TCP connection) shared by every slave on it.
    /// <see cref="Execute{T}"/> gives each request the bus to itself, and once a slave stops answering it is
    /// skipped until the next probe, so a dead device costs one timeout per <see cref="OfflineRetryInterval"/>
    /// instead of one per request.
    /// </summary>
    public abstract class ModbusCommunicationBase : IModbusCommunication
    {
        public abstract bool IsConnected { get; }

        public IModbusMaster ModbusMaster { get; protected set; }

        /// <summary>Consecutive failed requests before a slave is treated as offline.</summary>
        public int OfflineAfterFailures { get; set; } = 2;

        /// <summary>How often an offline slave is tried again.</summary>
        public TimeSpan OfflineRetryInterval { get; set; } = TimeSpan.FromSeconds(3);

        /// <summary>
        /// Opens the port and creates <see cref="ModbusMaster"/>. Implementations hold <see cref="SyncRoot"/> and call
        /// <see cref="ResetSlaveStates"/>, so no request runs while the port is reopened.
        /// </summary>
        public abstract bool Connect();

        /// <summary>Closes the port and clears <see cref="ModbusMaster"/>. Implementations hold <see cref="SyncRoot"/>.</summary>
        public abstract bool Disconnect();

        public T Execute<T>(byte slaveId, Func<IModbusMaster, T> request)
        {
            lock (_syncRoot)
            {
                IModbusMaster master = ModbusMaster ?? throw new InvalidOperationException($"{BusName} is not connected.");

                SlaveState state = _slaveStates.GetOrAdd(slaveId, _ => new SlaveState());

                bool wasOffline = state.Failures >= OfflineAfterFailures;
                if (wasOffline && DateTime.UtcNow < state.NextProbe)
                {
                    throw new ModbusSlaveOfflineException(BusName, slaveId);
                }

                try
                {
                    T result = request(master);

                    if (wasOffline)
                    {
                        Log.Info($"{BusName} slave {slaveId} is back online.");
                    }
                    state.Failures = 0;
                    return result;
                }
                // A SlaveException is an answer from the slave, so it is still online.
                catch (Exception ex) when (ex is not SlaveException)
                {
                    OnRequestFailed();

                    state.Failures++;
                    if (state.Failures >= OfflineAfterFailures)
                    {
                        if (wasOffline == false)
                        {
                            Log.Warn($"{BusName} slave {slaveId} stopped answering ({ex.Message}). Retry every {OfflineRetryInterval.TotalSeconds:0.#} s.");
                        }
                        state.NextProbe = DateTime.UtcNow + OfflineRetryInterval;
                    }
                    throw;
                }
            }
        }

        public void Execute(byte slaveId, Action<IModbusMaster> request)
        {
            Execute(slaveId, master =>
            {
                request(master);
                return true;
            });
        }

        /// <summary>
        /// True while the port is open and <paramref name="slaveId"/> has fewer than <see cref="OfflineAfterFailures"/>
        /// failed requests in a row. A slave not asked yet since Connect counts as online.
        /// Does not wait for the bus, so it is safe to call from the UI thread.
        /// </summary>
        public bool IsSlaveOnline(byte slaveId)
        {
            if (IsConnected == false) return false;

            return _slaveStates.TryGetValue(slaveId, out SlaveState? state) == false
                || state.Failures < OfflineAfterFailures;
        }

        /// <summary>Name used in log messages, e.g. the COM port.</summary>
        protected abstract string BusName { get; }

        /// <summary>The bus lock: every request holds it, and Connect / Disconnect must too.</summary>
        protected object SyncRoot => _syncRoot;

        /// <summary>Forgets which slaves were offline. Call it from Connect.</summary>
        protected void ResetSlaveStates()
        {
            _slaveStates.Clear();
        }

        /// <summary>Called under the bus lock after a request got no valid answer.</summary>
        protected virtual void OnRequestFailed()
        {
        }

        protected ILog Log { get; } = LogManager.GetLogger("Modbus");

        #region Privates
        private sealed class SlaveState
        {
            // Written under the bus lock, read without it by IsSlaveOnline.
            public volatile int Failures;
            public DateTime NextProbe;
        }

        private readonly object _syncRoot = new object();
        private readonly ConcurrentDictionary<byte, SlaveState> _slaveStates = new ConcurrentDictionary<byte, SlaveState>();
        #endregion
    }
}
