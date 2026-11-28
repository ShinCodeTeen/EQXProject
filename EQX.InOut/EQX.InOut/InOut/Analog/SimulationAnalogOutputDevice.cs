namespace EQX.InOut.InOut.Analog
{
    public class SimulationAnalogOutputDevice<TEnum> : AnalogOutputDeviceBase<TEnum> where TEnum : Enum
    {
        private readonly double[] _volts;

        public override bool IsConnected { get; protected set; }

        public SimulationAnalogOutputDevice()
            : base()
        {
            var outputIndex = (int[])Enum.GetValues(typeof(TEnum));

            _volts = new double[outputIndex.Length == 0 ? 0 : outputIndex.Max() + 1];
        }

        public override bool Connect()
        {
            IsConnected = true;
            return IsConnected;
        }

        public override bool Disconnect()
        {
            IsConnected = false;
            return true;
        }

        public override double GetVolt(int channel)
        {
            if (channel < 0 || channel >= _volts.Length) return 0.0;

            return _volts[channel];
        }

        public override void SetVolt(int channel, double voltage)
        {
            if (channel < 0 || channel >= _volts.Length) return;

            _volts[channel] = voltage;
        }
    }
}
