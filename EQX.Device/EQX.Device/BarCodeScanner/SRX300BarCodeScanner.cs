using EQX.Core.Communication;
using EQX.Core.InOut;
using EQX.Device.CognexDataMan150X;
using System;
using System.Diagnostics;
using System.IO.Ports;
using System.Threading;
using System.Threading.Tasks;

namespace EQX.Device.BarCodeScanner
{
    public class SRX300BarCodeScanner : BarCodeScannerBase, ISRX300BarCodeScanner
    {
        public const int DefaultBaudRate = 115200;
        public const int DefaultDataBits = 8;
        public const Parity DefaultParity = Parity.Even;
        public const StopBits DefaultStopBits = StopBits.One;

        public const string ReadErrorString = "ERROR";
        public const int DefaultReadTimeoutMs = 3000;

        private readonly SerialCommunicator _serialCommunicator;
        private readonly IDOutput? _triggerOn;
        private readonly IDInput? _readOk;
        private readonly IDInput? _readError;
        private readonly IDInput? _busy;

        private readonly object _lockObject = new object();
        private Task? _readTask;
        private CancellationTokenSource? _cancellationTokenSource;
        private bool _readErrorReceived;

        public override bool IsConnected => _serialCommunicator.IsConnected;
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

        public SRX300BarCodeScanner(int id,
                                    string name,
                                    SerialCommunicator serialCommunicator,
                                    IDOutput? triggerOn = null,
                                    IDInput? readOk = null,
                                    IDInput? readError = null,
                                    IDInput? busy = null) : base(id, name)
        {
            _serialCommunicator = serialCommunicator;

            _triggerOn = triggerOn;
            _readOk = readOk;
            _readError = readError;
            _busy = busy;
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
                    if (!_serialCommunicator.Connect())
                    {
                        return false;
                    }

                    TriggerSignal = false;

                    _cancellationTokenSource = new CancellationTokenSource();
                    _readTask = Task.Run(() => ReadDataContinuously(_cancellationTokenSource.Token));

                    return true;
                }
                catch
                {
                    _serialCommunicator.Disconnect();
                    return false;
                }
            }
        }

        public override bool Disconnect()
        {
            lock (_lockObject)
            {
                TriggerSignal = false;

                _cancellationTokenSource?.Cancel();

                var result = _serialCommunicator.Disconnect();

                _readTask?.Wait(1000);
                _readTask = null;
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;

                return result;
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
                    _serialCommunicator.Write(command + "\r");
                    return true;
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

        private void ReadDataContinuously(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested && IsConnected)
            {
                try
                {
                    if (_serialCommunicator.IsConnected)
                    {
                        string data = _serialCommunicator.Read();
                        if (!string.IsNullOrEmpty(data))
                        {
                            ProcessBarcodeData(data);
                        }
                    }
                    Thread.Sleep(10);
                }
                catch
                {
                    if (!cancellationToken.IsCancellationRequested)
                    {
                    }
                }
            }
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
