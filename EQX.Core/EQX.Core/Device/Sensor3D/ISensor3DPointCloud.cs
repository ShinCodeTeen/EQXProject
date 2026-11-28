namespace EQX.Core.Device.Sensor3D
{
    public interface ISensor3DPointCloud
    {
        event EventHandler<Sensor3DSurface>? ProfileReceived;

        event EventHandler<Sensor3DSurface>? SurfaceReceived;
    }
}
