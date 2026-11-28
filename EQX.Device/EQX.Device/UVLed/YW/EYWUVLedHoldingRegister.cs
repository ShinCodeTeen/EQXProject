namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Per-channel holding registers (Function 03 read / Function 06 write).
    /// Channel 1 uses these addresses as-is; Channel 2 uses the same offsets + 10.
    /// See "Table 3. MODBUS Holding Registers (Read/Write)" in the RS485 MODBUS communication specification.
    /// </summary>
    public enum EYWUVLedHoldingRegister : ushort
    {
        DisplayedIntensity = 0,
        UpperIntensityAlarmThreshold = 1,
        LowerIntensityAlarmThreshold = 2,
        RelativeUpperIntensityAlarmLimit = 3,
        RelativeLowerIntensityAlarmLimit = 4,
        IntensityMonitoringEnable = 5,
        UVEnergySamplingPeriod = 6,
        IntensityAlarmDelay = 7,
        LampOutputPowerPercentage = 8,
        MaxPermittedOutputCurrent = 9,
    }
}
