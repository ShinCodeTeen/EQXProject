namespace EQX.Core.Device.Sensor3D
{
    public interface ISensor3DJob
    {
        string LoadedJob { get; }

        bool LoadJob(string jobName);
    }
}
