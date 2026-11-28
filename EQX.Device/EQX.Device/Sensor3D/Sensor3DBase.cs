using EQX.Core.Device.Sensor3D;

namespace EQX.Device.Sensor3D
{
    public class Sensor3DBase : ISensor3D
    {
        public int Id { get; init; }
        public string Name { get; set; }

        public virtual bool IsConnected { get; protected set; }
        public virtual bool IsRunning { get; protected set; }
        public virtual string LoadedJob { get; protected set; } = string.Empty;
        public virtual string LastError { get; protected set; } = string.Empty;

        public virtual ESensor3DState State =>
            !IsConnected ? ESensor3DState.Disconnected
            : LastError.Length > 0 ? ESensor3DState.Error
            : IsRunning ? ESensor3DState.Running
            : ESensor3DState.Ready;

        public event EventHandler<Sensor3DMeasurement>? MeasurementReceived;
        public event EventHandler<Sensor3DSurface>? ProfileReceived;
        public event EventHandler<Sensor3DSurface>? SurfaceReceived;

        public Sensor3DBase(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public virtual bool Connect()
        {
            return true;
        }

        public virtual bool Disconnect()
        {
            return true;
        }

        public virtual bool Start()
        {
            return true;
        }

        public virtual bool Stop()
        {
            return true;
        }

        public virtual bool Trigger()
        {
            return true;
        }

        public virtual bool LoadJob(string jobName)
        {
            return true;
        }

        public virtual bool ReadMeasurements()
        {
            return IsConnected;
        }

        protected virtual void OnMeasurementReceived(Sensor3DMeasurement measurement)
        {
            MeasurementReceived?.Invoke(this, measurement);
        }

        protected virtual void OnProfileReceived(Sensor3DSurface profile)
        {
            ProfileReceived?.Invoke(this, profile);
        }

        protected virtual void OnSurfaceReceived(Sensor3DSurface surface)
        {
            SurfaceReceived?.Invoke(this, surface);
        }
    }
}
