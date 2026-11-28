using System.Runtime.Versioning;

namespace EQX.Device.BarCodeScanner.InSight
{
    [SupportedOSPlatform("windows")]
    public class SimulationInSightBarCodeScanner : InSightBarCodeScanner
    {
        private bool _isConnected;
        private bool _isOnline;
        private bool _isLive;
        private int _readCount;

        public SimulationInSightBarCodeScanner(int id, string name) : base(id, name, "127.0.0.1", string.Empty)
        {
        }

        public override bool IsConnected => _isConnected;
        public override bool IsOnline => _isOnline;
        public override bool IsLive => _isLive;

        public override bool Connect()
        {
            _isConnected = true;
            _isOnline = true;
            OnConnectionChanged();
            return true;
        }

        public override bool Disconnect()
        {
            _isConnected = false;
            _isOnline = false;
            _isLive = false;
            OnConnectionChanged();
            return true;
        }

        public override bool SetOnline(bool online)
        {
            if (_isConnected == false) return Fail("Not connected");

            _isOnline = online;
            OnConnectionChanged();
            return true;
        }

        public override bool SetLive(bool live)
        {
            if (_isConnected == false) return Fail("Not connected");

            _isLive = live;
            OnConnectionChanged();
            return true;
        }

        public override bool Trigger()
        {
            return GetResult();
        }

        public override bool GetResult()
        {
            if (_isConnected == false) return Fail("Not connected");

            _readCount++;
            string barcode = $"{Name}-{_readCount:D6}";
            OnReadCompleted(new BarcodeReadResult(_readCount, true, barcode, DateTime.Now));
            OnRawDataReceived(barcode);
            OnBarcodeReceived(barcode);
            return true;
        }

        public override bool GetFirmware()
        {
            if (_isConnected == false) return Fail("Not connected");

            OnRawDataReceived("Simulation");
            return true;
        }

        public override bool SetFloat(string cellOrTag, float value) => IsReady();
        public override bool SetInteger(string cellOrTag, int value) => IsReady();
        public override bool SetString(string cellOrTag, string value) => IsReady();
        public override bool SetCheckBox(string cellOrTag, bool value) => IsReady();
        public override bool SetListBoxIndex(string cellOrTag, int index) => IsReady();
        public override bool ClickButton(string cellOrTag) => IsReady();
        public override bool LoadJob(string fileName) => IsReady();
        public override bool SaveJob(string fileName) => IsReady();
        public override string? GetCellText(string cellOrTag) => IsReady() ? "0" : null;
        public override string[] GetJobFiles() => IsReady() ? new[] { "Simulation.job" } : Array.Empty<string>();

        private bool IsReady() => _isConnected || Fail("Not connected");
    }
}
