using EQX.Core.Communication.Modbus;
using EQX.Core.Device.SpeedController;
using log4net;

namespace EQX.Device.Inverter.FrenicMini
{
    public class FrenicMiniMonitor
    {
        public double OutputFrequency { get; init; }
        public double InputPowerPercent { get; init; }
        public double OutputCurrentPercent { get; init; }
        public double OutputVoltage { get; init; }
        public ushort OperationCommand { get; init; }
        public EFrenicMiniStatus Status { get; init; }
        public ushort OutputTerminals { get; init; }
        public EFrenicMiniAlarmCode LatestAlarm { get; init; }

        public bool IsRunning => (Status & (EFrenicMiniStatus.Forward | EFrenicMiniStatus.Reverse)) != 0;
        public bool HasAlarm => (Status & EFrenicMiniStatus.Alarm) != 0;

        public override string ToString()
        {
            return $"F={OutputFrequency:0.00}Hz I={OutputCurrentPercent:0.00}% V={OutputVoltage:0.0}V STATUS={Status} ALARM={LatestAlarm}";
        }
    }

    public class FrenicMiniC2 : ISpeedController
    {
        public FrenicMiniC2(int id, string name, IModbusCommunication modbusCommunication)
        {
            Id = id;
            Name = name;

            _modbusCommunication = modbusCommunication;
            _log = LogManager.GetLogger(name);
        }

        public int Id { get; }
        public string Name { get; }
        public bool IsConnected => _modbusCommunication.IsConnected;
        public bool IsForward { get; private set; } = true;
        public string LastError { get; private set; } = string.Empty;

        public bool Connect()
        {
            if (IsConnected) return true;
            return _modbusCommunication.Connect();
        }

        public bool Disconnect()
        {
            return _modbusCommunication.Disconnect();
        }

        public void Start()
        {
            Run(IsForward);
        }

        public void Stop()
        {
            WriteRegister(S06_OperationCommand, 0);
        }

        public void SetDirection(bool isCW)
        {
            IsForward = isCW;
        }

        public void SetSpeed(int speed)
        {
            WriteRegister(S05_FrequencyReference, (ushort)Math.Clamp(speed, 0, ushort.MaxValue));
        }

        public void SetAcceleration(int acceleration)
        {
            WriteRegister(S08_AccelerationTime, (ushort)Math.Clamp(acceleration, 0, MaxTimeRaw));
        }

        public void SetDeceleration(int deceleration)
        {
            WriteRegister(S09_DecelerationTime, (ushort)Math.Clamp(deceleration, 0, MaxTimeRaw));
        }

        public bool Run(bool isForward)
        {
            IsForward = isForward;
            return WriteRegister(S06_OperationCommand, isForward ? FwdBit : RevBit);
        }

        public bool RunForward() => Run(true);

        public bool RunReverse() => Run(false);

        public bool SetFrequency(double hz)
        {
            return WriteRegister(S05_FrequencyReference, (ushort)Math.Round(Math.Clamp(hz, 0, MaxFrequency) * 100));
        }

        public bool SetAccelerationTime(double seconds)
        {
            return WriteRegister(S08_AccelerationTime, (ushort)Math.Round(Math.Clamp(seconds, 0, MaxTimeRaw / 10.0) * 10));
        }

        public bool SetDecelerationTime(double seconds)
        {
            return WriteRegister(S09_DecelerationTime, (ushort)Math.Round(Math.Clamp(seconds, 0, MaxTimeRaw / 10.0) * 10));
        }

        public bool ResetAlarm()
        {
            return WriteRegister(S14_AlarmReset, 1);
        }

        public double? GetFrequencyReference()
        {
            ushort[]? data = ReadRegisters(M05_FrequencyReference, 1);
            return data == null ? null : data[0] / 100.0;
        }

        public double? GetOutputFrequency()
        {
            ushort[]? data = ReadRegisters(M09_OutputFrequency, 1);
            return data == null ? null : data[0] / 100.0;
        }

        public EFrenicMiniStatus? GetStatus()
        {
            ushort[]? data = ReadRegisters(M14_OperationStatus, 1);
            return data == null ? null : (EFrenicMiniStatus)data[0];
        }

        public EFrenicMiniAlarmCode? GetLatestAlarm()
        {
            ushort[]? data = ReadRegisters(M16_LatestAlarm, 1);
            return data == null ? null : (EFrenicMiniAlarmCode)data[0];
        }

        public EFrenicMiniAlarmCode[]? GetAlarmHistory()
        {
            ushort[]? data = ReadRegisters(M16_LatestAlarm, 4);
            return data?.Select(code => (EFrenicMiniAlarmCode)code).ToArray();
        }

        public int? GetDcLinkVoltage()
        {
            ushort[]? data = ReadRegisters(M21_DcLinkVoltage, 1);
            return data == null ? null : data[0];
        }

        public FrenicMiniMonitor? ReadMonitor()
        {
            ushort[]? data = ReadRegisters(M09_OutputFrequency, 8);
            if (data == null) return null;

            return new FrenicMiniMonitor
            {
                OutputFrequency = data[0] / 100.0,
                InputPowerPercent = data[1] / 100.0,
                OutputCurrentPercent = data[2] / 100.0,
                OutputVoltage = data[3] / 10.0,
                OperationCommand = data[4],
                Status = (EFrenicMiniStatus)data[5],
                OutputTerminals = data[6],
                LatestAlarm = (EFrenicMiniAlarmCode)data[7],
            };
        }

        public ushort? ReadFunctionCode(char group, int number)
        {
            ushort[]? data = ReadRegisters(FunctionCodeAddress(group, number), 1);
            return data?[0];
        }

        public bool WriteFunctionCode(char group, int number, ushort value)
        {
            return WriteRegister(FunctionCodeAddress(group, number), value);
        }

        public static ushort FunctionCodeAddress(char group, int number)
        {
            if (number < 0 || number > 99) throw new ArgumentOutOfRangeException(nameof(number));

            byte groupCode = group switch
            {
                'F' => 0x00,
                'E' => 0x01,
                'C' => 0x02,
                'P' => 0x03,
                'H' => 0x04,
                'A' => 0x05,
                'o' => 0x06,
                'S' => 0x07,
                'M' => 0x08,
                'r' => 0x0A,
                'J' => 0x0D,
                'y' => 0x0E,
                'W' => 0x0F,
                'X' => 0x10,
                'Z' => 0x11,
                'b' => 0x12,
                'd' => 0x13,
                _ => throw new ArgumentException($"Unknown function code group '{group}'", nameof(group)),
            };

            return (ushort)((groupCode << 8) | number);
        }

        private ushort[]? ReadRegisters(ushort address, ushort count)
        {
            lock (_lock)
            {
                try
                {
                    if (IsConnected == false)
                    {
                        LastError = "Not connected";
                        return null;
                    }

                    ushort[] data = _modbusCommunication.ModbusMaster.ReadHoldingRegisters((byte)Id, address, count);
                    LastError = string.Empty;
                    return data;
                }
                catch (Exception ex)
                {
                    LastError = $"Read 0x{address:X4} x{count} failed: {ex.Message}";
                    _log.Warn($"{Name} {LastError}");
                    return null;
                }
            }
        }

        private bool WriteRegister(ushort address, ushort value)
        {
            lock (_lock)
            {
                try
                {
                    if (IsConnected == false)
                    {
                        LastError = "Not connected";
                        return false;
                    }

                    _modbusCommunication.ModbusMaster.WriteSingleRegister((byte)Id, address, value);
                    LastError = string.Empty;
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = $"Write 0x{address:X4}={value} failed: {ex.Message}";
                    _log.Warn($"{Name} {LastError}");
                    return false;
                }
            }
        }

        private readonly IModbusCommunication _modbusCommunication;
        private readonly ILog _log;
        private readonly object _lock = new object();

        private const double MaxFrequency = 400.0;
        private const int MaxTimeRaw = 36000;

        private const ushort FwdBit = 0x0001;
        private const ushort RevBit = 0x0002;

        private const ushort S05_FrequencyReference = 0x0705;
        private const ushort S06_OperationCommand = 0x0706;
        private const ushort S08_AccelerationTime = 0x0708;
        private const ushort S09_DecelerationTime = 0x0709;
        private const ushort S14_AlarmReset = 0x070E;

        private const ushort M05_FrequencyReference = 0x0805;
        private const ushort M09_OutputFrequency = 0x0809;
        private const ushort M14_OperationStatus = 0x080E;
        private const ushort M16_LatestAlarm = 0x0810;
        private const ushort M21_DcLinkVoltage = 0x0815;
    }
}
