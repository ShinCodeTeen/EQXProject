namespace EQX.Core.Device.Sensor3D
{
    public interface ISensor3DControl
    {
        bool IsRunning { get; }

        bool Start();
        bool Stop();

        bool Trigger();
    }
}
