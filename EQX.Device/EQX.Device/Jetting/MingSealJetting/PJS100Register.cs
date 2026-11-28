namespace EQX.Device.Jetting
{
    public enum PJS100Register : ushort
    {
        SystemState = 0x0000,
        FaultCode = 0x0001,
        RiseTime = 0x0010,
        HoldTime = 0x0011,
        FallTime = 0x0012,
        Delay = 0x0013,
        TappetStroke = 0x0014,
        PulseNumber = 0x0015,
        WorkMode = 0x0016,
        CalibrationReading = 0x0024,
        CalibrationControl = 0x0025
    }
}
