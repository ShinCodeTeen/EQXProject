namespace EQX.Device.Jetting
{
    public class PJS100Parameter
    {
        /// <summary>Rise time in milliseconds. Register unit: 0.01 ms.</summary>
        public double RiseTime { get; set; }

        /// <summary>Hold time in milliseconds. Register unit: 0.01 ms.</summary>
        public double HoldTime { get; set; }

        /// <summary>Fall time in milliseconds. Register unit: 0.01 ms.</summary>
        public double FallTime { get; set; }

        /// <summary>Delay in milliseconds. Register unit: 0.1 ms.</summary>
        public double Delay { get; set; }

        /// <summary>Tappet stroke in percent.</summary>
        public int TappetStroke { get; set; }

        public int PulseNumber { get; set; }

        /// <summary>1 Point / 2 Line / 3 Cleaning.</summary>
        public int WorkMode { get; set; }
    }
}
