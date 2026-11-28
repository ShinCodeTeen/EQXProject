using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Snapshot of one channel's input registers (Table 2), refreshed by <see cref="YWUVLed.RefreshStatus"/>.
    /// </summary>
    public class YWUVLedChannelStatus : ObservableObject
    {
        private EYWUVLedRunningState state = EYWUVLedRunningState.Disabled;
        public EYWUVLedRunningState State
        {
            get => state;
            set => SetProperty(ref state, value);
        }

        private double intensity;
        /// <summary>Measured UV intensity, in mW/cm².</summary>
        public double Intensity
        {
            get => intensity;
            set => SetProperty(ref intensity, value);
        }

        private double relativeIntensity;
        /// <summary>Measured UV intensity relative to the reference intensity, in %.</summary>
        public double RelativeIntensity
        {
            get => relativeIntensity;
            set => SetProperty(ref relativeIntensity, value);
        }

        private double temperature;
        /// <summary>Lamp temperature, in °C.</summary>
        public double Temperature
        {
            get => temperature;
            set => SetProperty(ref temperature, value);
        }

        private double externalTemperature;
        /// <summary>External temperature probe reading, in °C.</summary>
        public double ExternalTemperature
        {
            get => externalTemperature;
            set => SetProperty(ref externalTemperature, value);
        }

        private double energy;
        /// <summary>UV energy measured during one sampling period, in mJ/cm².</summary>
        public double Energy
        {
            get => energy;
            set => SetProperty(ref energy, value);
        }

        private double referenceIntensity;
        /// <summary>Reference intensity representing 100%, in mW/cm².</summary>
        public double ReferenceIntensity
        {
            get => referenceIntensity;
            set => SetProperty(ref referenceIntensity, value);
        }

        private TimeSpan operatingTime;
        /// <summary>Accumulated lamp operating time.</summary>
        public TimeSpan OperatingTime
        {
            get => operatingTime;
            set => SetProperty(ref operatingTime, value);
        }
    }
}
