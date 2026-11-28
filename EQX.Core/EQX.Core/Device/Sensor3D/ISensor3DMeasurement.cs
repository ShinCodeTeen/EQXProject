namespace EQX.Core.Device.Sensor3D
{
    public interface ISensor3DMeasurement
    {
        event EventHandler<Sensor3DMeasurement>? MeasurementReceived;

        bool ReadMeasurements();
    }
}
