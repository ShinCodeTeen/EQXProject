using EQX.Core.Communication;
using EQX.Core.InOut;
using EQX.Device.CognexDataMan150X;
using System;
using System.Net;

namespace EQX.Device.BarCodeScanner
{
    /// <summary>
    /// KEYENCE SR-X300 code reader over Ethernet (TCP socket communication).
    /// Same device and same commands as <see cref="SRX300BarCodeScanner"/>, only the transport changes:
    /// this class is a TCP client, the reader waits as a TCP server on its [Port (Waiting)].
    /// Reference: SR-X Series User's Manual (GB SR-X UM).
    ///
    /// Reader side (AutoID Network Navigator):
    ///  - [Ethernet] tab: IP address / Subnet Mask of the reader.
    ///  - [Command communication] and [Ethernet data (server)]: TCP, Port (Waiting) = 9004.
    ///    They share the one connection, so read data and command responses arrive on the same socket.
    ///  - [Format]: Header = none, Terminator = 0D (CR).
    ///
    /// With isUseIO, trigger and status stay on the IO of the machine, like the serial version: the
    /// TRIGGER output drives the reader IN terminal (timing input) and the OK / ERROR / BUSY inputs
    /// are fed by its OUT terminals (UM p.28-29). Without it the IO is left alone and the reader is
    /// driven over Ethernet only, with the LON/LOFF commands (UM p.102).
    /// </summary>
    public class SRX300BarCodeScannerEthernet : BarCodeScannerBase, ISRX300BarCodeScanner
    {
        /// <summary>[Port (Waiting)] default of command communication and Ethernet data server (UM p.55).</summary>
        public const int DefaultPort = 9004;

        /// <summary>Reader IP address out of the box, with BOOTP disabled (UM p.99).</summary>
        public const string DefaultIPAddress = "192.168.100.100";

        /// <summary>Read error code the reader sends when the code cannot be read (UM p.89).</summary>
        public const string ReadErrorString = "ERROR";

        /// <summary>Default terminator, [CR] 0x0D (UM p.89).</summary>
        public const string Terminator = "\r";

        private readonly TCPEventCommunicator _tcpCommunicator;
        private readonly IDOutput? _triggerOn;
        private readonly IDInput? _readOk;
        private readonly IDInput? _readError;
        private readonly IDInput? _busy;

        private readonly object _lockObject = new object();
        private bool _readErrorReceived;

        public override bool IsConnected => _tcpCommunicator.IsConnected;

        public IPAddress IpAddress { get; }

        public int Port { get; }

        /// <summary>False: the IO is not touched at all, trigger and stop go out as LON/LOFF.</summary>
        public bool IsUseIO { get; }

        public bool TriggerSignal
        {
            get => _triggerOn != null && _triggerOn.Value;
            set
            {
                if (_triggerOn == null) return;

                _triggerOn.Value = value;
            }
        }

        public bool IsReadOk => _readOk != null && _readOk.Value;

        public bool IsReadError => _readError != null && _readError.Value;

        public bool IsBusy => _busy != null && _busy.Value;
        public bool IsReadErrorReceived => _readErrorReceived;

        public SRX300BarCodeScannerEthernet(int id,
                                            string name,
                                            string ipAddress,
                                            int port = DefaultPort,
                                            bool isUseIO = true,
                                            IDOutput? triggerOn = null,
                                            IDInput? readOk = null,
                                            IDInput? readError = null,
                                            IDInput? busy = null)
            : this(id, name, IPAddress.Parse(ipAddress), port, isUseIO, triggerOn, readOk, readError, busy)
        {
        }

        public SRX300BarCodeScannerEthernet(int id,
                                            string name,
                                            IPAddress ipAddress,
                                            int port = DefaultPort,
                                            bool isUseIO = true,
                                            IDOutput? triggerOn = null,
                                            IDInput? readOk = null,
                                            IDInput? readError = null,
                                            IDInput? busy = null) : base(id, name)
        {
            IpAddress = ipAddress;
            Port = port;
            IsUseIO = isUseIO;

            _tcpCommunicator = new TCPEventCommunicator(id, $"{name}Ethernet", ipAddress, port);
            _tcpCommunicator.OnMessageResponsed += (_, data) => ProcessBarcodeData(data);
            _triggerOn = isUseIO ? triggerOn : null;
            _readOk = isUseIO ? readOk : null;
            _readError = isUseIO ? readError : null;
            _busy = isUseIO ? busy : null;
        }

        public override bool Connect()
        {
            if (IsConnected)
            {
                return false;
            }

            lock (_lockObject)
            {
                try
                {
                    if (!_tcpCommunicator.Connect())
                    {
                        return false;
                    }

                    TriggerSignal = false;

                    return true;
                }
                catch
                {
                    _tcpCommunicator.Disconnect();
                    return false;
                }
            }
        }

        public override bool Disconnect()
        {
            lock (_lockObject)
            {
                TriggerSignal = false;

                return _tcpCommunicator.Disconnect();
            }
        }

        public override bool SendCommand(string command)
        {
            if (!IsConnected)
            {
                return false;
            }

            lock (_lockObject)
            {
                try
                {
                    return _tcpCommunicator.SendData(command + Terminator);
                }
                catch
                {
                    return false;
                }
            }
        }

        public override bool Trigger()
        {
            _readErrorReceived = false;

            if (_triggerOn != null)
            {
                TriggerSignal = true;
                return true;
            }

            return SendCommand("LON");
        }

        public bool StopTrigger()
        {
            if (_triggerOn != null)
            {
                TriggerSignal = false;
                return true;
            }

            return SendCommand("LOFF");
        }

        public override bool GetFirmware()
        {
            return SendCommand("KEYENCE");
        }

        public bool Reset()
        {
            TriggerSignal = false;

            return SendCommand("RESET");
        }

        public bool ClearBuffer()
        {
            return SendCommand("BCLR");
        }

        private void ProcessBarcodeData(string data)
        {
            string[] lines = data.Split(new[] { '\r', '\n', (char)0x02, (char)0x03, (char)0x1B },
                                        StringSplitOptions.RemoveEmptyEntries);

            foreach (string line in lines)
            {
                string trimmedLine = line.Trim();

                if (string.IsNullOrEmpty(trimmedLine))
                {
                    continue;
                }

                if (trimmedLine == ReadErrorString)
                {
                    _readErrorReceived = true;
                    continue;
                }

                if (trimmedLine.StartsWith("OK", StringComparison.OrdinalIgnoreCase) ||
                    trimmedLine.StartsWith("ER", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                OnBarcodeReceived(trimmedLine);
            }
        }
    }
}
