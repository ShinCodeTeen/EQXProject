namespace EQX.Device.Inverter.FrenicMini
{
    [Flags]
    public enum EFrenicMiniStatus : ushort
    {
        None = 0,
        Forward = 1 << 0,
        Reverse = 1 << 1,
        DcBraking = 1 << 2,
        Shutdown = 1 << 3,
        Braking = 1 << 4,
        DcLinkEstablished = 1 << 5,
        TorqueLimiting = 1 << 6,
        VoltageLimiting = 1 << 7,
        CurrentLimiting = 1 << 8,
        Accelerating = 1 << 9,
        Decelerating = 1 << 10,
        Alarm = 1 << 11,
        CommunicationEffective = 1 << 12,
        Busy = 1 << 15,
    }
}
