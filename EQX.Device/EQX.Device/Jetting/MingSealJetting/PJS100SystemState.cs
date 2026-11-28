namespace EQX.Device.Jetting
{
    public enum PJS100SystemState : ushort
    {
        Idle = 0x01,
        Running = 0x02,
        Fault = 0x03,
        Calibration = 0x04,
        ParameterSetting = 0x05,
        MaintenanceRequired = 0x06
    }
}
