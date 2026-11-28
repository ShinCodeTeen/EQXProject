namespace EQX.Core.Device.Sensor3D
{
    public class Sensor3DSurface
    {
        public const short InvalidRange = short.MinValue;

        public ulong FrameIndex { get; init; }

        public int Width { get; init; }

        public int Length { get; init; }

        public double XResolution { get; init; }
        public double YResolution { get; init; }
        public double ZResolution { get; init; }

        public double XOffset { get; init; }
        public double YOffset { get; init; }
        public double ZOffset { get; init; }

        public short[] Ranges { get; init; } = Array.Empty<short>();

        public double GetX(int column) => XOffset + column * XResolution;

        public double GetY(int row) => YOffset + row * YResolution;

        public double GetZ(int column, int row)
        {
            short range = Ranges[row * Width + column];
            return range == InvalidRange ? double.NaN : ZOffset + range * ZResolution;
        }
    }
}
