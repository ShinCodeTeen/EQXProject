namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Holding registers that apply to the whole unit (not duplicated per channel).
    /// See "Table 3. MODBUS Holding Registers (Read/Write)" in the RS485 MODBUS communication specification.
    /// </summary>
    public enum EYWUVLedSystemRegister : ushort
    {
        LedDriverAlarmFeedbackVoltage = 20,
        LedDriverAlarmDelay = 21,
        LedDriverAlarmSignalDuration = 22,
        UserInterfaceLockState = 23,
        Channel2Enable = 24,
        ManualOperationEnable = 25,
        TimerSetting = 31,
        ExternalTemperatureUpperLimit = 34,
        UserInterfaceUnlockPassword = 35,
        RS485Address = 36,
        RtcYear = 37,
        RtcMonth = 38,
        RtcDay = 39,
        RtcHour = 40,
        RtcMinute = 41,
        RtcSecond = 42,
        ControlSourceSelection = 43,
        LampCommand = 44,
        AlarmClearCommand = 45,
    }
}
