using EQX.Core.Common;

namespace EQX.Core.Device.Sensor3D
{
    public interface ISensor3D : IIdentifier, IHandleConnection,
        ISensor3DControl, ISensor3DJob, ISensor3DMeasurement, ISensor3DPointCloud, ISensor3DStatus
    {
    }
}
