using System.Net;
using System.Net.Sockets;
using System.Reflection;
using EQX.Core.Common;
using log4net;
using Sres.Net.EEIP;

namespace EQX.Core.Communication
{
    public class EtherNetIPCommunicator : IHandleConnection, IIdentifier, IDisposable
    {
        public const int DefaultTcpPort = 44818;
        public const ushort DefaultOriginatorUdpPort = 2222;
        private const int ConnectionTimeoutMultiplier = 32;
        public EtherNetIPCommunicator(
            int index,
            string name,
            IPAddress iPAddress,
            byte outputAssemblyInstance,
            byte inputAssemblyInstance,
            int outputSize,
            int inputSize,
            int rpiMs = 10,
            int port = DefaultTcpPort,
            ushort originatorUdpPort = DefaultOriginatorUdpPort,
            byte configAssemblyInstance = 1,
            bool outputRunIdleHeader = true,
            bool fixedSize = true,
            bool detectSizes = true)
        {
            if (outputSize < 0 || inputSize < 0)
                throw new ArgumentException("Connection sizes cannot be negative.");

            Id = index;
            Name = name;
            IPAddress = iPAddress ?? throw new ArgumentNullException(nameof(iPAddress));
            Port = port;
            OutputSize = outputSize;
            InputSize = inputSize;

            _outputInstance = outputAssemblyInstance;
            _inputInstance = inputAssemblyInstance;
            _configInstance = configAssemblyInstance;
            _rpiMs = Math.Max(1, rpiMs);
            _originatorUdpPort = originatorUdpPort;
            _outputRunIdleHeader = outputRunIdleHeader;
            _fixedSize = fixedSize;
            _detectSizes = detectSizes;

            InputTimeoutMs = Math.Max(200, _rpiMs * ConnectionTimeoutMultiplier);
            _cyclicOutputData = new byte[outputSize];
            _log = LogManager.GetLogger(name);
        }

        #region Properties
        public int Id { get; init; }
        public string Name { get; init; }
        public IPAddress IPAddress { get; protected set; }
        public int Port { get; protected set; }

        public int OutputSize { get; private set; }

        public int InputSize { get; private set; }

        public int InputTimeoutMs { get; set; }

        public int FirstInputTimeoutMs { get; set; } = 2000;

        public bool IsConnected
        {
            get
            {
                if (_ioOpen == false) return false;

                long age = InputAgeMs;
                return age >= 0 && age <= InputTimeoutMs;
            }
        }

        public long InputAgeMs
        {
            get
            {
                EEIPClient? client = _client;
                if (client == null) return -1;

                DateTime last = client.LastReceivedImplicitMessage;
                if (last == DateTime.MinValue) return -1;

                return (long)(DateTime.Now - last).TotalMilliseconds;
            }
        }

        public EEIPClient? Client => _client;
        #endregion
        public bool Connect()
        {
            lock (_syncRoot)
            {
                CloseQuietly();

                EEIPClient? client = null;

                try
                {
                    client = new EEIPClient
                    {
                        IPAddress = IPAddress.ToString(),
                        TCPPort = (ushort)Port,
                        OriginatorUDPPort = _originatorUdpPort,
                        AssemblyObjectClass = 0x04,
                        ConfigurationAssemblyInstanceID = _configInstance,
                        O_T_InstanceID = _outputInstance,
                        T_O_InstanceID = _inputInstance,
                        O_T_RealTimeFormat = _outputRunIdleHeader ? RealTimeFormat.Header32Bit : RealTimeFormat.Modeless,
                        T_O_RealTimeFormat = RealTimeFormat.Modeless,
                        O_T_ConnectionType = ConnectionType.Point_to_Point,
                        T_O_ConnectionType = ConnectionType.Point_to_Point,     // library default is Multicast
                        O_T_Priority = Priority.Scheduled,
                        T_O_Priority = Priority.Scheduled,
                        O_T_VariableLength = _fixedSize == false,
                        T_O_VariableLength = _fixedSize == false,
                        RequestedPacketRate_O_T = (uint)_rpiMs * 1000,
                        RequestedPacketRate_T_O = (uint)_rpiMs * 1000,
                    };

                    client.RegisterSession();

                    if (_detectSizes) DetectAssemblySizes(client);

                    client.O_T_Length = (ushort)OutputSize;
                    client.T_O_Length = (ushort)InputSize;

                    lock (_outputLock)
                    {
                        client.O_T_IOData = _cyclicOutputData;
                    }

                    client.LastReceivedImplicitMessage = DateTime.MinValue;
                    client.ForwardOpen();

                    _client = client;
                    _ioOpen = true;

                    if (WaitForInput(FirstInputTimeoutMs) == false)
                    {
                        _log.Error($"Forward_Open to {Name} succeeded but no cyclic data arrived within {FirstInputTimeoutMs} ms. " +
                                   $"Check the input assembly instance ({_inputInstance}) and that UDP {_originatorUdpPort} is not blocked.");
                        CloseQuietly();
                        return false;
                    }

                    _log.Info($"Connect to device {Name} success. {IPAddress}:{Port}, " +
                              $"assembly {_outputInstance} out / {_inputInstance} in, " +
                              $"{OutputSize} bytes out / {InputSize} bytes in @ {_rpiMs} ms, UDP {_originatorUdpPort}.");

                    return true;
                }
                catch (Exception ex)
                {
                    _log.Error($"Failed to connect device {Name} ({IPAddress}:{Port}): {ex.Message}");

                    if (client != null) _client = client;
                    CloseQuietly();
                    return false;
                }
            }
        }

        public bool Disconnect()
        {
            lock (_syncRoot)
            {
                CloseQuietly();
            }

            return true;
        }

        public void Dispose()
        {
            Disconnect();
        }

        private void CloseQuietly()
        {
            EEIPClient? client = _client;

            _client = null;
            _ioOpen = false;

            if (client == null) return;

            bool closedCleanly = false;

            try
            {
                client.ForwardClose();
                closedCleanly = true;
            }
            catch (Exception ex)
            {
                _log.Warn($"Forward_Close on {Name} failed: {ex.Message}");
            }

            if (closedCleanly == false)
                ReleaseUdpSocket(client);

            try
            {
                client.UnRegisterSession();
            }
            catch (Exception)
            {
                // Session may already be gone; the library closes its TCP socket either way.
            }
        }
        private void ReleaseUdpSocket(EEIPClient client)
        {
            try
            {
                Type type = client.GetType();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

                type.GetField("udpClientReceiveClosed", flags)?.SetValue(client, true);
                type.GetField("stopUDP", flags)?.SetValue(client, true);

                FieldInfo? socketField = type.GetField("udpClientReceive", flags);
                (socketField?.GetValue(client) as UdpClient)?.Close();

                _log.Warn($"Released UDP {_originatorUdpPort} of {Name} manually after the failed Forward_Close.");
            }
            catch (Exception ex)
            {
                _log.Error($"Could not release UDP {_originatorUdpPort} of {Name}: {ex.Message}. " +
                           $"A reconnect may need another OriginatorUDPPort or a restart.");
            }
        }

        private void DetectAssemblySizes(EEIPClient client)
        {
            try
            {
                ushort detectedOutput = client.Detect_O_T_Length();
                ushort detectedInput = client.Detect_T_O_Length();

                if (detectedOutput > 0 && detectedOutput != OutputSize)
                {
                    _log.Warn($"{Name} reports {detectedOutput} bytes for assembly {_outputInstance} (O->T), configured was {OutputSize}. Using {detectedOutput}.");
                    OutputSize = detectedOutput;
                }

                if (detectedInput > 0 && detectedInput != InputSize)
                {
                    _log.Warn($"{Name} reports {detectedInput} bytes for assembly {_inputInstance} (T->O), configured was {InputSize}. Using {detectedInput}.");
                    InputSize = detectedInput;
                }

                if (_cyclicOutputData.Length != OutputSize)
                {
                    byte[] resized = new byte[OutputSize];

                    lock (_outputLock)
                    {
                        Buffer.BlockCopy(_cyclicOutputData, 0, resized, 0, Math.Min(_cyclicOutputData.Length, resized.Length));
                        _cyclicOutputData = resized;
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"Could not read the assembly sizes from {Name} ({ex.Message}); " +
                          $"keeping the configured {OutputSize} / {InputSize} bytes.");
            }
        }

        #region Cyclic output data access
        /// <summary>Replaces the whole block of data that is re-sent on every cycle.</summary>
        public bool WriteOutputData(byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            return WriteOutputData(data, 0, data.Length, 0);
        }

        /// <summary>Copies <paramref name="count"/> bytes into the cyclic output data at <paramref name="outputOffset"/>.</summary>
        public bool WriteOutputData(byte[] data, int offset, int count, int outputOffset)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            lock (_outputLock)
            {
                if (outputOffset < 0 || count < 0 || outputOffset + count > _cyclicOutputData.Length)
                    throw new ArgumentOutOfRangeException(nameof(count),
                        $"Cyclic output data of {Name} holds {_cyclicOutputData.Length} bytes, cannot write {count} bytes at {outputOffset}.");

                Buffer.BlockCopy(data, offset, _cyclicOutputData, outputOffset, count);
            }

            return PushCyclicOutput();
        }

        /// <summary>Writes one little-endian word of the cyclic output data.</summary>
        public bool WriteOutputWord(int wordIndex, ushort value)
        {
            lock (_outputLock)
            {
                int offset = wordIndex * 2;

                if (offset < 0 || offset + 2 > _cyclicOutputData.Length)
                    throw new ArgumentOutOfRangeException(nameof(wordIndex));

                _cyclicOutputData[offset] = (byte)(value & 0xFF);
                _cyclicOutputData[offset + 1] = (byte)(value >> 8);
            }

            return PushCyclicOutput();
        }

        /// <summary>Snapshot of the newest data produced by the device.</summary>
        public byte[] ReadInputData()
        {
            byte[] cyclicInput = new byte[InputSize];

            EEIPClient? client = _client;
            if (client == null) return cyclicInput;

            // The library hands out a clone of its whole 505 byte buffer, not just InputSize bytes.
            byte[] source = client.T_O_IOData;
            Buffer.BlockCopy(source, 0, cyclicInput, 0, Math.Min(cyclicInput.Length, source.Length));

            return cyclicInput;
        }

        /// <summary>Reads one little-endian word produced by the device.</summary>
        public ushort ReadInputWord(int wordIndex)
        {
            byte[] cyclicInput = ReadInputData();
            int offset = wordIndex * 2;

            if (offset < 0 || offset + 2 > cyclicInput.Length)
                throw new ArgumentOutOfRangeException(nameof(wordIndex));

            return (ushort)(cyclicInput[offset] | (cyclicInput[offset + 1] << 8));
        }

        /// <summary>Blocks until the device produces the next frame. Use it to synchronise on fresh data.</summary>
        public bool WaitForInput(int timeoutMs)
        {
            EEIPClient? client = _client;
            if (client == null) return false;

            DateTime baseline = client.LastReceivedImplicitMessage;
            int start = Environment.TickCount;

            while (Environment.TickCount - start <= timeoutMs)
            {
                if (client.LastReceivedImplicitMessage != baseline) return true;

                Thread.Sleep(2);
            }

            return false;
        }

        /// <summary>
        /// Re-sends the whole block. The library hands out a clone in the O_T_IOData getter, so an
        /// element assignment on it would be lost - the array always has to be assigned as a whole.
        /// </summary>
        private bool PushCyclicOutput()
        {
            EEIPClient? client = _client;
            if (client == null) return false;

            lock (_outputLock)
            {
                client.O_T_IOData = _cyclicOutputData;
            }

            return IsConnected;
        }
        #endregion

        #region Private(s)
        private readonly ILog _log;
        private readonly object _syncRoot = new object();
        private readonly object _outputLock = new object();

        private readonly byte _outputInstance;
        private readonly byte _inputInstance;
        private readonly byte _configInstance;
        private readonly int _rpiMs;
        private readonly ushort _originatorUdpPort;
        private readonly bool _outputRunIdleHeader;
        private readonly bool _fixedSize;
        private readonly bool _detectSizes;

        /// <summary>
        /// The O-&gt;T data the library re-sends on every RPI. Writing here sends nothing by
        /// itself, it changes what every following cycle carries until the next write.
        /// </summary>
        private byte[] _cyclicOutputData;
        private EEIPClient? _client;
        private volatile bool _ioOpen;
        #endregion
    }
}
