namespace EQX.Core.Device.Sensor3D
{
    public interface ISensor3DStatus
    {
        ESensor3DState State { get; }

        string LastError { get; }
    }
}
