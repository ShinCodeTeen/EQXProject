using EQX.Core.Device.Sensor3D;

namespace EQX.Device.Sensor3D.Gocator
{
    public class SimulationGocator5504 : Sensor3DBase
    {
        private const int PointsPerProfile = 1792;
        private const double XResolutionMm = 0.0025;
        private const double ZResolutionMm = 0.00016;
        private const int SurfaceLength = 100;

        private ulong _frameIndex;

        public SimulationGocator5504(int id, string name) : base(id, name)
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

        public override bool LoadJob(string jobName)
        {
            if (IsConnected == false) return false;

            LoadedJob = jobName;
            return true;
        }

        public override bool Trigger()
        {
            if (IsRunning == false) return false;

            ulong frameIndex = ++_frameIndex;
            OnMeasurementReceived(new Sensor3DMeasurement { FrameIndex = frameIndex, Id = 0, Value = 0, IsPass = true });
            OnProfileReceived(FlatScan(frameIndex, 1));
            OnSurfaceReceived(FlatScan(frameIndex, SurfaceLength));
            return true;
        }

        private static Sensor3DSurface FlatScan(ulong frameIndex, int length) => new Sensor3DSurface
        {
            FrameIndex = frameIndex,
            Width = PointsPerProfile,
            Length = length,
            XResolution = XResolutionMm,
            YResolution = XResolutionMm,
            ZResolution = ZResolutionMm,
            Ranges = new short[PointsPerProfile * length],
        };
    }
}
