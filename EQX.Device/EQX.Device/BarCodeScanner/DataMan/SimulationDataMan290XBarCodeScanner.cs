using System.Runtime.Versioning;

namespace EQX.Device.BarCodeScanner.DataMan
{
    [SupportedOSPlatform("windows")]
    public class SimulationDataMan290XBarCodeScanner : DataMan290XBarCodeScanner
    {
        private readonly Dictionary<string, string> _settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["DEVICE.FIRMWARE-VER"] = "Simulation",
            ["DEVICE.TYPE"] = "DM290X",
            ["CAMERA.EXPOSURE"] = "1000",
            ["CAMERA.GAIN"] = "1.00",
            ["CAMERA.AUTO-REGULATION"] = "OFF",
            ["TUNE.STATUS"] = "OFF",
        };
        private bool _isConnected;
        private bool _isLive;
        private int _readCount;

        public SimulationDataMan290XBarCodeScanner(int id, string name) : base(id, name, "127.0.0.1")
        {
        }

        public override bool IsConnected => _isConnected;
        public override bool IsOnline => _isConnected;
        public override bool IsLive => _isLive;

        public override bool Connect()
        {
            _isConnected = true;
            OnConnectionChanged();
            return true;
        }

        public override bool Disconnect()
        {
            _isConnected = false;
            _isLive = false;
            OnConnectionChanged();
            return true;
        }

        public override bool Trigger()
        {
            if (_isConnected == false) return Fail("Not connected");

            _readCount++;
            string barcode = $"{Name}-{_readCount:D6}";
            OnReadCompleted(new BarcodeReadResult(_readCount, true, barcode, DateTime.Now));
            OnRawDataReceived(barcode);
            OnBarcodeReceived(barcode);
            return true;
        }

        public override bool SendCommand(string command)
        {
            if (_isConnected == false) return Fail("Not connected");

            OnRawDataReceived(string.Empty);
            return true;
        }

        public override bool SetLive(bool live)
        {
            if (_isConnected == false) return Fail("Not connected");

            _isLive = live;
            OnConnectionChanged();
            return true;
        }

        public override string? GetSetting(string name)
        {
            if (_isConnected == false)
            {
                Fail("Not connected");
                return null;
            }

            return _settings.TryGetValue(name, out string? value) ? value : string.Empty;
        }

        public override bool SetSetting(string name, string value)
        {
            if (_isConnected == false) return Fail("Not connected");

            _settings[name] = value;
            return true;
        }

        public override bool SaveSettings() => _isConnected || Fail("Not connected");

        public override bool Tune(int timeoutMs, CancellationToken token = default) => _isConnected || Fail("Not connected");
    }
}
