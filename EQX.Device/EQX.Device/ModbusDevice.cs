using EQX.Core.Communication.Modbus;
using EQX.Core.Device.Indicator;
using log4net;
using System.Collections.Concurrent;
using System.Threading;

namespace EQX.Device
{
    public class ModbusDevice<EKeys> : IModbusDevice<EKeys> where EKeys : Enum
    {
        IModbusCommunication modbusCommunication { get; }

        public object this[EKeys key]
        {
            get
            {
                // While polling, readers (UI bindings) get the latest value without waiting on the bus.
                if (IsPolling) return LastValue(key);

                return ReadValue(key);
            }
            set => SetValue(key, value);
        }

        public ModbusDevice(int id, string name, IModbusCommunication modbusCommunication)
        {
            Id = id;
            Name = name;

            this.modbusCommunication = modbusCommunication;
        }

        public bool IsConnected => modbusCommunication.IsConnected;

        /// <summary>Port open and this device answering. <see cref="IsConnected"/> only says the port is open.</summary>
        public bool IsOnline => modbusCommunication.IsSlaveOnline((byte)Id);

        public int Id { get; }

        public string Name { get; }

        public bool IsPolling => _pollingCts != null;

        public bool Connect()
        {
            return modbusCommunication.Connect();
        }

        public bool Disconnect()
        {
            return modbusCommunication.Disconnect();
        }

        /// <summary>
        /// Reads <paramref name="keys"/> (all keys when empty) on a background thread, waiting <paramref name="intervalMs"/> ms
        /// after each round. While polling, the indexer getter returns the last value read instead of going to the device.
        /// </summary>
        public void StartPolling(int intervalMs, params EKeys[] keys)
        {
            if (intervalMs <= 0) throw new ArgumentOutOfRangeException(nameof(intervalMs), intervalMs, "Polling interval must be > 0 ms");
            if (_pollingCts != null) return;

            EKeys[] pollKeys = keys.Length > 0 ? keys : KeyAddressPairs.Keys.ToArray();
            _pollingCts = new CancellationTokenSource();
            CancellationToken token = _pollingCts.Token;

            Task.Factory.StartNew(() =>
            {
                while (token.IsCancellationRequested == false)
                {
                    foreach (EKeys key in pollKeys)
                    {
                        ReadValue(key);
                    }
                    token.WaitHandle.WaitOne(intervalMs);
                }
            }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public void StopPolling()
        {
            _pollingCts?.Cancel();
            _pollingCts = null;
        }

        protected virtual object GetValue(EKeys key)
        {
            try
            {
                if (IsConnected == false) return 0;

                if (KeyNumberOfBits[key] != 1 &&
                    KeyNumberOfBits[key] % 16 != 0)
                {
                    throw new ArgumentException("keyNumberOfBits 1, 16, 32, 48... support only");
                }

                byte slaveId = (byte)Id;
                ushort address = KeyAddressPairs[key];

                if (KeyNumberOfBits[key] == 16)
                {
                    return modbusCommunication.Execute(slaveId, master => master.ReadHoldingRegisters(slaveId, address, 1)[0]);
                }
                if (KeyNumberOfBits[key] % 16 == 0)
                {
                    ushort count = (ushort)(KeyNumberOfBits[key] / 16);
                    return modbusCommunication.Execute(slaveId, master => master.ReadHoldingRegisters(slaveId, address, count));
                }
                if (KeyNumberOfBits[key] == 1)
                {
                    return modbusCommunication.Execute(slaveId, master => master.ReadCoils(slaveId, address, 1)[0]);
                }

                return null; // This should not happen
            }
            catch (ModbusSlaveOfflineException)
            {
                // Already logged once by the bus when the slave went offline.
                return 0;
            }
            catch (Exception ex)
            {
                //_log.Error($"{Name} (ID {Id}) read {key} failed: {ex.Message}");
                return 0;
            }
        }

        protected virtual void SetValue(EKeys key, object value)
        {
            try
            {
                if (IsConnected == false) return;

                if (KeyNumberOfBits[key] != 1 &&
                    KeyNumberOfBits[key] % 16 != 0)
                {
                    throw new ArgumentException("keyNumberOfBits 1, 16, 32, 48... support only");
                }

                byte slaveId = (byte)Id;
                ushort address = KeyAddressPairs[key];

                if (KeyNumberOfBits[key] == 16)
                {
                    modbusCommunication.Execute(slaveId, master => master.WriteSingleRegister(slaveId, address, Convert.ToUInt16(value)));
                    return;
                }
                if (KeyNumberOfBits[key] % 16 == 0)
                {
                    modbusCommunication.Execute(slaveId, master => master.WriteMultipleRegisters(slaveId, address, (ushort[])value));
                    return;
                }
                if (KeyNumberOfBits[key] == 1)
                {
                    modbusCommunication.Execute(slaveId, master => master.WriteSingleCoil(slaveId, address, (bool)value));
                    return;
                }
            }
            catch (ModbusSlaveOfflineException) { }
            catch (Exception ex)
            {
                _log.Error($"{Name} (ID {Id}) write {key} failed: {ex.Message}");
            }
        }

        protected Dictionary<EKeys, ushort> KeyAddressPairs { get; set; }
        protected Dictionary<EKeys, uint> KeyNumberOfBits { get; set; }

        #region Privates
        private object ReadValue(EKeys key)
        {
            object newValue = GetValue(key);
            if (newValue == null) return LastValue(key);

            _lastValues[key] = newValue;
            return newValue;
        }

        private object LastValue(EKeys key)
        {
            return _lastValues.TryGetValue(key, out object? value) ? value : 0;
        }

        // One slot per key: a failed read of one key must never return another key's value.
        private readonly ConcurrentDictionary<EKeys, object> _lastValues = new ConcurrentDictionary<EKeys, object>();
        private readonly ILog _log = LogManager.GetLogger("Modbus");
        private CancellationTokenSource? _pollingCts;
        #endregion
    }
}
