namespace EQX.Core.Device.Sensor3D
{
    public class Sensor3DMeasurement
    {
        public ulong FrameIndex { get; init; }

        public int Id { get; init; }

        public double Value { get; init; }

        public bool IsPass { get; init; }

        public bool IsValid => !double.IsNaN(Value);
    }
}
