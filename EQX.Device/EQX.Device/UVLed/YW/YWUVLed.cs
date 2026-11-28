using EQX.Core.Communication.Modbus;
using log4net;
using System;

namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Dual-channel UV curing lamp controlled over RS485 MODBUS RTU.
    /// Register map and command sequence come from the "RS485 MODBUS Communication Protocol"
    /// specification (UV_MODBUS): 19200 bps, 8 data bits, even parity, 1 stop bit (8-E-1), no flow control.
    /// The station address configured on the physical unit (holding register 36) must match <see cref="Id"/>.
    /// </summary>
    public class YWUVLed : UVLedBase
    {
        #region Properties
        public override bool IsConnected => _modbusCommunication.IsConnected;

        /// <summary>Latest known status of Channel 1. Call <see cref="RefreshStatus"/> to update it.</summary>
        public YWUVLedChannelStatus Channel1Status { get; } = new YWUVLedChannelStatus();

        /// <summary>Latest known status of Channel 2. Call <see cref="RefreshStatus"/> to update it.</summary>
        public YWUVLedChannelStatus Channel2Status { get; } = new YWUVLedChannelStatus();

        /// <summary>Latest known alarm code (input register 18). Call <see cref="ReadAlarmCode"/> to update it.</summary>
        public EYWUVLedAlarmCode AlarmCode { get; private set; } = EYWUVLedAlarmCode.NoAlarm;
        #endregion

        #region Constructor
        /// <summary>
        /// </summary>
        /// <param name="name">Display name / log source.</param>
        /// <param name="id">RS485 station address (1-247). Must match holding register 36 on the physical unit.</param>
        /// <param name="modbusCommunication">RS485 MODBUS RTU transport (19200, 8-E-1, no flow control).</param>
        public YWUVLed(string name, int id, IModbusCommunication modbusCommunication) : base(name, id)
        {
            _modbusCommunication = modbusCommunication;
            _log = LogManager.GetLogger(Name);
        }
        #endregion

        #region Connection
        public override bool Connect()
        {
            if (IsConnected)
                return true;
            return _modbusCommunication.Connect();
        }

        public override bool Disconnect()
        {
            if (!IsConnected)
                return true;
            return _modbusCommunication.Disconnect();
        }
        #endregion

        #region IUVLed
        /// <summary>Sets the displayed (target) intensity of both channels, in mW/cm².</summary>
        public override void SetValue(double value)
        {
            SetIntensity(EYWUVLedChannel.Channel1, value);
            SetIntensity(EYWUVLedChannel.Channel2, value);
        }

        /// <summary>Sets the Timed Control mode timer duration, in seconds (holding register 31).</summary>
        public override void LedOnTime(double second)
        {
            WriteSystemRegister(EYWUVLedSystemRegister.TimerSetting, ToScaledUInt16(second, 10));
        }

        /// <summary>Turns every channel ON or OFF through the MODBUS lamp-command register (44).</summary>
        public override void SetAll(bool isOn)
        {
            EnableModbusControl();
            WriteSystemRegister(EYWUVLedSystemRegister.LampCommand, (ushort)(isOn ? EYWUVLedLampCommand.AllOn : EYWUVLedLampCommand.AllOff));
        }

        /// <summary>Reads the alarm code (input register 18) and returns true while an alarm is active.</summary>
        public override bool AlarmCheck()
        {
            return ReadAlarmCode() != EYWUVLedAlarmCode.NoAlarm;
        }
        #endregion

        #region Channel control
        /// <summary>Turns one channel ON, leaving the other channel's command bit untouched.</summary>
        public void TurnOn(EYWUVLedChannel channel)
        {
            EnableModbusControl();
            ushort bit = ChannelBit(channel);
            ushort current = ReadSystemRegister(EYWUVLedSystemRegister.LampCommand);
            WriteSystemRegister(EYWUVLedSystemRegister.LampCommand, (ushort)(current | bit));
        }

        /// <summary>Turns one channel OFF, leaving the other channel's command bit untouched.</summary>
        public void TurnOff(EYWUVLedChannel channel)
        {
            ushort bit = ChannelBit(channel);
            ushort current = ReadSystemRegister(EYWUVLedSystemRegister.LampCommand);
            WriteSystemRegister(EYWUVLedSystemRegister.LampCommand, (ushort)(current & ~bit));
        }

        /// <summary>Sets the displayed (target) intensity of one channel, in mW/cm².</summary>
        public void SetIntensity(EYWUVLedChannel channel, double intensityMwPerCm2)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.DisplayedIntensity, ToScaledUInt16(intensityMwPerCm2, 10));
        }

        /// <summary>Reads back the displayed (target) intensity of one channel, in mW/cm².</summary>
        public double GetDisplayedIntensity(EYWUVLedChannel channel)
        {
            return ReadChannelRegister(channel, EYWUVLedHoldingRegister.DisplayedIntensity) / 10.0;
        }

        /// <summary>
        /// Sets the lamp output power of one channel, in %.
        /// Corresponds to the specification's "Read the Set Power" example (holding register 8/18).
        /// </summary>
        public void SetLampOutputPower(EYWUVLedChannel channel, double percent)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.LampOutputPowerPercentage, ToScaledUInt16(percent, 10));
        }

        /// <summary>Reads the lamp output power of one channel, in %.</summary>
        public double GetLampOutputPower(EYWUVLedChannel channel)
        {
            return ReadChannelRegister(channel, EYWUVLedHoldingRegister.LampOutputPowerPercentage) / 10.0;
        }

        /// <summary>Sets the absolute intensity alarm thresholds of one channel, in mW/cm².</summary>
        public void SetIntensityAlarmThresholds(EYWUVLedChannel channel, double upperMwPerCm2, double lowerMwPerCm2)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.UpperIntensityAlarmThreshold, ToScaledUInt16(upperMwPerCm2, 10));
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.LowerIntensityAlarmThreshold, ToScaledUInt16(lowerMwPerCm2, 10));
        }

        /// <summary>Sets the relative intensity alarm limits of one channel, in % of the reference intensity.</summary>
        public void SetRelativeIntensityAlarmLimits(EYWUVLedChannel channel, double upperPercent, double lowerPercent)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.RelativeUpperIntensityAlarmLimit, ToScaledUInt16(upperPercent, 10));
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.RelativeLowerIntensityAlarmLimit, ToScaledUInt16(lowerPercent, 10));
        }

        /// <summary>Enables or disables intensity monitoring/alarming for one channel.</summary>
        public void SetIntensityMonitoringEnable(EYWUVLedChannel channel, bool enable)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.IntensityMonitoringEnable, (ushort)(enable ? 1 : 0));
        }

        /// <summary>Sets the UV energy sampling period of one channel, in seconds.</summary>
        public void SetUVEnergySamplingPeriod(EYWUVLedChannel channel, double seconds)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.UVEnergySamplingPeriod, ToScaledUInt16(seconds, 10));
        }

        /// <summary>Sets how long an abnormal intensity condition must persist before alarming, in seconds.</summary>
        public void SetIntensityAlarmDelay(EYWUVLedChannel channel, double seconds)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.IntensityAlarmDelay, ToScaledUInt16(seconds, 10));
        }

        /// <summary>Sets the maximum permitted output current of one channel, in mA.</summary>
        public void SetMaxOutputCurrent(EYWUVLedChannel channel, int milliAmps)
        {
            WriteChannelRegister(channel, EYWUVLedHoldingRegister.MaxPermittedOutputCurrent, (ushort)milliAmps);
        }
        #endregion

        #region System-level control
        /// <summary>Enables (true) or disables (false) Channel 2.</summary>
        public void SetChannel2Enable(bool enable)
        {
            WriteSystemRegister(EYWUVLedSystemRegister.Channel2Enable, (ushort)(enable ? 1 : 0));
        }

        /// <summary>Enables or disables manual operation from the unit's touchscreen.</summary>
        public void SetManualOperationEnable(bool enable)
        {
            WriteSystemRegister(EYWUVLedSystemRegister.ManualOperationEnable, (ushort)(enable ? 1 : 0));
        }

        /// <summary>Locks or unlocks the unit's touchscreen user interface.</summary>
        public void SetUserInterfaceLock(bool locked)
        {
            WriteSystemRegister(EYWUVLedSystemRegister.UserInterfaceLockState, (ushort)(locked ? 1 : 0));
        }

        /// <summary>Sets the external temperature probe's upper alarm limit, in °C.</summary>
        public void SetExternalTemperatureUpperLimit(double celsius)
        {
            WriteSystemRegister(EYWUVLedSystemRegister.ExternalTemperatureUpperLimit, ToScaledUInt16(celsius, 10));
        }

        /// <summary>
        /// Writes the unit's real-time clock. Registers 37-42 must be written together with Function 16
        /// (per the specification), so this issues a single WriteMultipleRegisters request.
        /// </summary>
        public void SyncDateTime(DateTime dateTime)
        {
            ushort[] values =
            {
                (ushort)dateTime.Year,
                (ushort)dateTime.Month,
                (ushort)dateTime.Day,
                (ushort)dateTime.Hour,
                (ushort)dateTime.Minute,
                (ushort)dateTime.Second,
            };

            WriteHoldingWords((ushort)EYWUVLedSystemRegister.RtcYear, values);
        }

        /// <summary>
        /// Clears the active alarm (equivalent to pressing the Reset key). Per the specification, register 45
        /// must not be written while no fault is present, so this is a no-op unless an alarm is currently active.
        /// </summary>
        public void ClearAlarm()
        {
            if (ReadAlarmCode() == EYWUVLedAlarmCode.NoAlarm)
                return;

            WriteSystemRegister(EYWUVLedSystemRegister.AlarmClearCommand, 0);
        }
        #endregion

        #region Status polling
        /// <summary>Reads all of one channel's input registers (Table 2) and updates its status snapshot.</summary>
        public YWUVLedChannelStatus RefreshStatus(EYWUVLedChannel channel)
        {
            ushort baseAddress = (ushort)(channel == EYWUVLedChannel.Channel2 ? ChannelInputRegisterOffset : 0);
            ushort[] registers = ReadInputWords(baseAddress, 9);

            YWUVLedChannelStatus status = channel == EYWUVLedChannel.Channel1 ? Channel1Status : Channel2Status;

            status.State = Enum.IsDefined(typeof(EYWUVLedRunningState), (int)registers[0])
                ? (EYWUVLedRunningState)registers[0]
                : status.State;
            status.Intensity = registers[1] / 10.0;
            status.RelativeIntensity = registers[2] / 10.0;
            status.Temperature = ToSigned(registers[3]) / 10.0;
            status.ExternalTemperature = ToSigned(registers[4]) / 10.0;
            status.Energy = registers[5] / 10.0;
            status.ReferenceIntensity = registers[6] / 10.0;
            status.OperatingTime = TimeSpan.FromSeconds(((uint)registers[8] << 16) | registers[7]);

            return status;
        }

        /// <summary>Convenience helper that refreshes Channel 1, Channel 2 and the alarm code in one call.</summary>
        public void RefreshAllStatus()
        {
            RefreshStatus(EYWUVLedChannel.Channel1);
            RefreshStatus(EYWUVLedChannel.Channel2);
            ReadAlarmCode();
        }

        /// <summary>Reads input register 18 and updates <see cref="AlarmCode"/>.</summary>
        public EYWUVLedAlarmCode ReadAlarmCode()
        {
            ushort[] register = ReadInputWords(AlarmCodeInputRegister, 1);
            AlarmCode = Enum.IsDefined(typeof(EYWUVLedAlarmCode), (int)register[0])
                ? (EYWUVLedAlarmCode)register[0]
                : EYWUVLedAlarmCode.NoAlarm;
            return AlarmCode;
        }
        #endregion

        #region Privates
        private const ushort ChannelHoldingRegisterOffset = 10;
        private const ushort ChannelInputRegisterOffset = 9;
        private const ushort AlarmCodeInputRegister = 18;

        private readonly IModbusCommunication _modbusCommunication;
        private readonly ILog _log;

        private static ushort ChannelBit(EYWUVLedChannel channel) =>
            (ushort)(channel == EYWUVLedChannel.Channel1 ? EYWUVLedLampCommand.Channel1On : EYWUVLedLampCommand.Channel2On);

        private void EnableModbusControl()
        {
            // Register 43 is not retained after power-up (resets to 0), so it is (re)armed before every command.
            WriteSystemRegister(EYWUVLedSystemRegister.ControlSourceSelection, 1);
        }

        private ushort ReadSystemRegister(EYWUVLedSystemRegister register) => ReadHoldingWords((ushort)register, 1)[0];

        private void WriteSystemRegister(EYWUVLedSystemRegister register, ushort value) => WriteHoldingWord((ushort)register, value);

        private ushort ReadChannelRegister(EYWUVLedChannel channel, EYWUVLedHoldingRegister register) =>
            ReadHoldingWords(ChannelAddress(channel, register), 1)[0];

        private void WriteChannelRegister(EYWUVLedChannel channel, EYWUVLedHoldingRegister register, ushort value) =>
            WriteHoldingWord(ChannelAddress(channel, register), value);

        private static ushort ChannelAddress(EYWUVLedChannel channel, EYWUVLedHoldingRegister register) =>
            (ushort)((ushort)register + (channel == EYWUVLedChannel.Channel2 ? ChannelHoldingRegisterOffset : 0));

        private ushort[] ReadHoldingWords(ushort address, ushort count)
        {
            if (!IsConnected)
                return new ushort[count];

            try
            {
                return _modbusCommunication.Execute((byte)Id, master => master.ReadHoldingRegisters((byte)Id, address, count));
            }
            catch (ModbusSlaveOfflineException)
            {
                return new ushort[count];
            }
            catch (Exception ex)
            {
                _log.Error($"ReadHoldingRegisters(addr={address}, count={count}) failed: {ex.Message}");
                return new ushort[count];
            }
        }

        private ushort[] ReadInputWords(ushort address, ushort count)
        {
            if (!IsConnected)
                return new ushort[count];

            try
            {
                return _modbusCommunication.Execute((byte)Id, master => master.ReadInputRegisters((byte)Id, address, count));
            }
            catch (ModbusSlaveOfflineException)
            {
                return new ushort[count];
            }
            catch (Exception ex)
            {
                _log.Error($"ReadInputRegisters(addr={address}, count={count}) failed: {ex.Message}");
                return new ushort[count];
            }
        }

        private void WriteHoldingWord(ushort address, ushort value)
        {
            if (!IsConnected)
                return;

            try
            {
                _modbusCommunication.Execute((byte)Id, master => master.WriteSingleRegister((byte)Id, address, value));
            }
            catch (ModbusSlaveOfflineException) { }
            catch (Exception ex)
            {
                _log.Error($"WriteSingleRegister(addr={address}, value={value}) failed: {ex.Message}");
            }
        }

        private void WriteHoldingWords(ushort address, ushort[] values)
        {
            if (!IsConnected)
                return;

            try
            {
                _modbusCommunication.Execute((byte)Id, master => master.WriteMultipleRegisters((byte)Id, address, values));
            }
            catch (ModbusSlaveOfflineException) { }
            catch (Exception ex)
            {
                _log.Error($"WriteMultipleRegisters(addr={address}, count={values.Length}) failed: {ex.Message}");
            }
        }

        private static short ToSigned(ushort value) => unchecked((short)value);

        private static ushort ToScaledUInt16(double value, double scale) =>
            (ushort)Math.Round(value * scale, MidpointRounding.AwayFromZero);
        #endregion
    }
}
