namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Software-only stand-in for <see cref="YWUVLed"/>, used in SIMULATION builds when no physical
    /// RS485 UV lamp is connected. Commands are accepted immediately and just update the local status
    /// snapshot instead of talking to real hardware.
    /// </summary>
    public class SimulationYWUVLed : UVLedBase
    {
        public YWUVLedChannelStatus Channel1Status { get; } = new YWUVLedChannelStatus();
        public YWUVLedChannelStatus Channel2Status { get; } = new YWUVLedChannelStatus();
        public EYWUVLedAlarmCode AlarmCode { get; private set; } = EYWUVLedAlarmCode.NoAlarm;

        public SimulationYWUVLed(string name, int id) : base(name, id)
        {
        }

        public override bool IsConnected => true;

        public override bool Connect() => true;

        public override bool Disconnect() => true;

        public override void SetValue(double value)
        {
            Channel1Status.Intensity = value;
            Channel2Status.Intensity = value;
        }

        public override void LedOnTime(double second)
        {
        }

        public override void SetAll(bool isOn)
        {
            EYWUVLedRunningState state = isOn ? EYWUVLedRunningState.ManualRunning : EYWUVLedRunningState.ManualStop;
            Channel1Status.State = state;
            Channel2Status.State = state;
        }

        public override bool AlarmCheck() => AlarmCode != EYWUVLedAlarmCode.NoAlarm;

        public void TurnOn(EYWUVLedChannel channel) =>
            ChannelStatus(channel).State = EYWUVLedRunningState.ManualRunning;

        public void TurnOff(EYWUVLedChannel channel) =>
            ChannelStatus(channel).State = EYWUVLedRunningState.ManualStop;

        private YWUVLedChannelStatus ChannelStatus(EYWUVLedChannel channel) =>
            channel == EYWUVLedChannel.Channel1 ? Channel1Status : Channel2Status;
    }
}
