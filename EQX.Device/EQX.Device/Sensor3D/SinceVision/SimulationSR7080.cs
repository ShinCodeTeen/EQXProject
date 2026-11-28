using EQX.Core.Device.Sensor3D;
using System.Globalization;

namespace EQX.Device.Sensor3D.SinceVision
{
    public class SimulationSR7080 : Sensor3DBase
    {
        private ulong _frameIndex;

        public SimulationSR7080(int id, string name) : base(id, name)
        {
        }

        public override bool Connect()
        {
            IsConnected = true;
            return true;
        }

        public override bool Disconnect()
        {
            IsConnected = false;
            IsRunning = false;
            return true;
        }

        public override bool Start()
        {
            IsRunning = IsConnected;
            return IsRunning;
        }

        public override bool Stop()
        {
            IsRunning = false;
            return true;
        }

        public override bool Trigger()
        {
            return IsConnected;
        }

        public override bool LoadJob(string jobName)
        {
            if (IsConnected == false) return false;
            if (int.TryParse(jobName, NumberStyles.None, CultureInfo.InvariantCulture, out int program) == false || program > SR7080.MaxProgramNumber) return false;

            LoadedJob = program.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        public override bool ReadMeasurements()
        {
            if (IsConnected == false) return false;

            ulong frameIndex = ++_frameIndex;
            for (int id = 1; id <= SR7080.OutCount; id++)
            {
                OnMeasurementReceived(new Sensor3DMeasurement { FrameIndex = frameIndex, Id = id, Value = 0, IsPass = true });
            }

            return true;
        }
    }
}
