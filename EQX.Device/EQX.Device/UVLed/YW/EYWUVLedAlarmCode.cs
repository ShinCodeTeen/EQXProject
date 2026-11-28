namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Alarm code reported in input register 18.
    /// See "Table 2. MODBUS Input Registers (Read Only)" in the RS485 MODBUS communication specification.
    /// </summary>
    public enum EYWUVLedAlarmCode
    {
        NoAlarm = 0,
        Lamp1TimeoutAlarm = 1,
        Lamp2TimeoutAlarm = 3,
        Lamp1OvertemperatureAlarm = 5,
        Lamp2OvertemperatureAlarm = 7,
        Lamp1OpenCircuitAlarm = 9,
        Lamp2OpenCircuitAlarm = 11,
        Lamp1LowIntensityAlarm = 13,
        Lamp2LowIntensityAlarm = 15,
        ExternalAlarm = 17,
        ExternalTemperatureAlarm = 19,
        Lamp1HighIntensityAlarm = 21,
        Lamp2HighIntensityAlarm = 23,
        Lamp1FailedToTurnOn = 25,
        Lamp2FailedToTurnOn = 27,
    }
}
