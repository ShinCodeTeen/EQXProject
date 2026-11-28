namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Channel operating state, reported in input register 0 (Channel 1) / 9 (Channel 2).
    /// See "Table 2. MODBUS Input Registers (Read Only)" in the RS485 MODBUS communication specification.
    /// </summary>
    public enum EYWUVLedRunningState
    {
        Disabled = 0,
        FaultAlarm = 1,
        IdleFaultReset = 10,
        ManualStop = 11,
        WiredTriggerStop = 12,
        TimedStop = 13,
        WaitingForWiredTrigger = 14,
        WaitingForTimedWiredTrigger = 15,
        ManualRunning = 16,
        WiredTriggerRunning = 17,
        TimedRunning = 18,
        TimedWiredTriggerRunning = 19,
    }
}
