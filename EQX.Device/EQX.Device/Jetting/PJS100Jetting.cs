using EQX.Core.Common;
using EQX.Core.Communication.Modbus;
using log4net;

namespace EQX.Device.Jetting
{
    public class PJS100Jetting : INameable, IIdentifier, IHandleConnection
    {
        const byte ControllerAddress = 0x01;
        const ushort PulseParameterCount = 0x0007;
        const ushort SystemStateCount = 0x0002;
        const bool ControllerLittleEndianWord = false;
        public const double RiseFallHoldUnitMs = 0.01;
        public const double DelayUnitMs = 0.1;
        readonly IModbusCommunication _modbus;
        readonly ILog Log;
        readonly object _lock = new();

        public int Id { get; set; }
        public string Name { get; set; }
        public bool IsConnected => _modbus.IsConnected;

        public PJS100Jetting(int id, string name, IModbusCommunication modbus)
        {
            Id = id;
            Name = name;
            _modbus = modbus ?? throw new ArgumentNullException(nameof(modbus));
            Log = LogManager.GetLogger(Name);
        }

        #region Connection
        public bool Connect()
        {
            lock (_lock)
            {
                return IsConnected || _modbus.Connect();
            }
        }
        public bool Disconnect()
        {
            lock (_lock)
            {
                return !IsConnected || _modbus.Disconnect();
            }
        }

        public bool Reconnect()
        {
            lock (_lock)
            {
                _modbus.Disconnect();
                return _modbus.Connect();
            }
        }

        public bool CheckCommunication()
        {
            if (!IsConnected) return false;

            lock (_lock)
            {
                try
                {
                    ushort[] raw = ReadHoldingRegisters((ushort)PJS100Register.SystemState, SystemStateCount);
                    return raw.Length == SystemStateCount;
                }
                catch
                {
                    return false;
                }
            }
        }
        #endregion

        #region Pulse Parameter
        /// <summary>
        /// Convert engineering units (ms / % / count) and write pulse parameters 0x0010~0x0016.
        /// </summary>
        public bool WriteParameter(PJS100Parameter parameter)
        {
            ArgumentNullException.ThrowIfNull(parameter);

            try
            {
                ushort riseTime = ToTimeRegister(parameter.RiseTime, RiseFallHoldUnitMs, 1, 1000);
                ushort holdTime = ToTimeRegister(parameter.HoldTime, RiseFallHoldUnitMs, 1, 10000);
                ushort fallTime = ToTimeRegister(parameter.FallTime, RiseFallHoldUnitMs, 1, 1000);
                ushort delay = ToTimeRegister(parameter.Delay, DelayUnitMs, 1, 10000);
                ushort tappetStroke = (ushort)Math.Clamp(parameter.TappetStroke, 1, 100);
                ushort pulseNumber = (ushort)Math.Clamp(parameter.PulseNumber, 1, 9999);

                CheckValid(riseTime, 1, 1000, nameof(parameter.RiseTime));
                CheckValid(holdTime, 1, 10000, nameof(parameter.HoldTime));
                CheckValid(fallTime, 1, 1000, nameof(parameter.FallTime));
                CheckValid(delay, 1, 10000, nameof(parameter.Delay));
                CheckValid(tappetStroke, 1, 100, nameof(parameter.TappetStroke));
                CheckValid(pulseNumber, 1, 9999, nameof(parameter.PulseNumber));

                if (!Enum.IsDefined(typeof(PJS100WorkMode), (ushort)parameter.WorkMode))
                {
                    throw new ArgumentOutOfRangeException(nameof(parameter.WorkMode), parameter.WorkMode, "Valid values: Point(1), Line(2), Cleaning(3)");
                }

                return WriteSingleRegister((ushort)PJS100Register.RiseTime, riseTime)
                    && WriteSingleRegister((ushort)PJS100Register.HoldTime, holdTime)
                    && WriteSingleRegister((ushort)PJS100Register.FallTime, fallTime)
                    && WriteSingleRegister((ushort)PJS100Register.Delay, delay)
                    && WriteSingleRegister((ushort)PJS100Register.TappetStroke, tappetStroke)
                    && WriteSingleRegister((ushort)PJS100Register.PulseNumber, pulseNumber)
                    && WriteSingleRegister((ushort)PJS100Register.WorkMode, (ushort)parameter.WorkMode);
            }
            catch (Exception ex)
            {
                Log.Error("Write jetting parameter failed.", ex);
                return false;
            }
        }

        public bool WriteRiseTime(double milliseconds)
        {
            return WriteScaledTime(PJS100Register.RiseTime, milliseconds, RiseFallHoldUnitMs, 1, 1000, nameof(PJS100Parameter.RiseTime));
        }

        public bool WriteHoldTime(double milliseconds)
        {
            return WriteScaledTime(PJS100Register.HoldTime, milliseconds, RiseFallHoldUnitMs, 1, 10000, nameof(PJS100Parameter.HoldTime));
        }

        public bool WriteFallTime(double milliseconds)
        {
            return WriteScaledTime(PJS100Register.FallTime, milliseconds, RiseFallHoldUnitMs, 1, 1000, nameof(PJS100Parameter.FallTime));
        }

        public bool WriteDelay(double milliseconds)
        {
            return WriteScaledTime(PJS100Register.Delay, milliseconds, DelayUnitMs, 1, 10000, nameof(PJS100Parameter.Delay));
        }

        public bool WriteTappetStroke(int percent)
        {
            ushort value = (ushort)Math.Clamp(percent, 1, 100);
            CheckValid(value, 1, 100, nameof(PJS100Parameter.TappetStroke));
            return WriteSingleRegister((ushort)PJS100Register.TappetStroke, value);
        }

        public bool WritePulseNumber(int count)
        {
            ushort value = (ushort)Math.Clamp(count, 1, 9999);
            CheckValid(value, 1, 9999, nameof(PJS100Parameter.PulseNumber));
            return WriteSingleRegister((ushort)PJS100Register.PulseNumber, value);
        }

        public bool WriteWorkMode(int workMode)
        {
            if (!Enum.IsDefined(typeof(PJS100WorkMode), (ushort)workMode))
            {
                throw new ArgumentOutOfRangeException(nameof(workMode), workMode, "Valid values: Point(1), Line(2), Cleaning(3)");
            }

            return WriteSingleRegister((ushort)PJS100Register.WorkMode, (ushort)workMode);
        }

        bool WriteScaledTime(PJS100Register register, double milliseconds, double unitMs, ushort min, ushort max, string name)
        {
            ushort value = ToTimeRegister(milliseconds, unitMs, min, max);
            CheckValid(value, min, max, name);
            return WriteSingleRegister((ushort)register, value);
        }

        static ushort ToTimeRegister(double milliseconds, double unitMs, ushort min, ushort max)
        {
            int raw = (int)Math.Round(milliseconds / unitMs, MidpointRounding.AwayFromZero);
            return (ushort)Math.Clamp(raw, min, max);
        }

        static double FromTimeRegister(ushort raw, double unitMs) => raw * unitMs;

        /// <summary>
        /// Read 0x0010~0x0016 and convert register values to engineering units.
        /// </summary>
        public bool ReadParameter(out PJS100Parameter parameter)
        {
            parameter = new PJS100Parameter();
            ushort[] values = ReadRegisters((ushort)PJS100Register.RiseTime, PulseParameterCount);

            if (values.Length != PulseParameterCount)
            {
                Log.Warn("Read jetting parameter failed.");
                return false;
            }

            if (!Enum.IsDefined(typeof(PJS100WorkMode), values[6]) || values[6] == 0)
            {
                Log.Warn("Read jetting parameter failed or WorkMode is invalid.");
                return false;
            }

            parameter.RiseTime = FromTimeRegister(values[0], RiseFallHoldUnitMs);
            parameter.HoldTime = FromTimeRegister(values[1], RiseFallHoldUnitMs);
            parameter.FallTime = FromTimeRegister(values[2], RiseFallHoldUnitMs);
            parameter.Delay = FromTimeRegister(values[3], DelayUnitMs);
            parameter.TappetStroke = values[4];
            parameter.PulseNumber = values[5];
            parameter.WorkMode = values[6];
            return true;
        }

        #endregion

        #region System State

        /// <summary>
        /// Read system state and fault code.
        ///
        /// Function : 0x03
        /// Address  : 0x0000
        /// Quantity : 0x0002
        ///
        /// Register 0 = System State
        /// Register 1 = Fault Code
        /// </summary>
        public PJS100Status ReadStatus()
        {
            ushort[] values = ReadRegisters((ushort)PJS100Register.SystemState, SystemStateCount);
            if (values.Length != SystemStateCount) return new();
            if (!Enum.IsDefined(typeof(PJS100SystemState), values[0]))
            {
                return new();
            }
            return new PJS100Status
            {
                SystemState = (PJS100SystemState)values[0],
                FaultCode = values[1]
            };
        }

        public bool AlarmCheck()
        {
            return ReadStatus().IsFault;
        }

        #endregion

        #region Calibration

        /// <summary>
        /// Start tappet calibration.
        ///
        /// Function : 0x10
        /// Address  : 0x0025
        /// Quantity : 0x0001
        /// Value    : 0x00FF
        /// </summary>
        public bool StartCalibration()
        {
            return WriteMultipleRegisters((ushort)PJS100Register.CalibrationControl,
                new[] { (ushort)PJS100Calibration.Start });
        }

        /// <summary>
        /// Stop tappet calibration.
        ///
        /// Function : 0x10
        /// Address  : 0x0025
        /// Quantity : 0x0001
        /// Value    : 0x0000
        /// </summary>
        public bool StopCalibration()
        {
            return WriteMultipleRegisters((ushort)PJS100Register.CalibrationControl, new[] { (ushort)PJS100Calibration.Stop });
        }

        /// <summary>
        /// Read calibration value.
        ///
        /// Function : 0x03
        /// Address  : 0x0024
        /// Quantity : 0x0001
        /// </summary>
        public ushort ReadCalibrationValue()
        {
            ushort[] values = ReadRegisters((ushort)PJS100Register.CalibrationReading, 1);
            if (values.Length != 1) return 0;
            return values[0];
        }

        #endregion

        #region Modbus Read

        ushort[] ReadRegisters(ushort address, ushort count)
        {
            if (!IsConnected)
            {
                Log.Warn("MingSeal PJS-100 is not connected.");
                return Array.Empty<ushort>();
            }
            lock (_lock)
            {
                try
                {
                    return ConvertWordEndian(ReadHoldingRegisters(address, count));
                }
                catch (ModbusSlaveOfflineException)
                {
                    return Array.Empty<ushort>();
                }
                catch (Exception ex)
                {
                    Log.Error($"ReadRegisters Address=0x{address:X4}, Count={count}", ex);
                    return Array.Empty<ushort>();
                }
            }
        }

        // PJS100ModbusRTU reads with its own framing (the controller pads the byte count); other transports use NModbus.
        ushort[] ReadHoldingRegisters(ushort address, ushort count)
        {
            return _modbus.Execute(ControllerAddress, master => _modbus is PJS100ModbusRTU rtu
                ? rtu.ReadingRegisters(ControllerAddress, address, count)
                : master.ReadHoldingRegisters(ControllerAddress, address, count));
        }

        #endregion

        #region Modbus Write

        bool WriteSingleRegister(ushort address, ushort value)
        {
            if (!IsConnected)
            {
                Log.Warn("MingSeal PJS-100 is not connected.");
                return false;
            }

            lock (_lock)
            {
                try
                {
                    ushort payload = ConvertWordEndian(new[] { value })[0];
                    _modbus.Execute(ControllerAddress, master => master.WriteSingleRegister(ControllerAddress, address, payload));
                    return true;
                }
                catch (ModbusSlaveOfflineException)
                {
                    return false;
                }
                catch (Exception ex)
                {
                    Log.Error($"WriteSingleRegister Address=0x{address:X4}, Value={value}", ex);
                    return false;
                }
            }
        }

        bool WriteMultipleRegisters(ushort address, ushort[] values)
        {
            if (!IsConnected)
            {
                Log.Warn("MingSeal PJS-100 is not connected.");
                return false;
            }

            lock (_lock)
            {
                try
                {
                    ushort[] payload = ConvertWordEndian(values);
                    _modbus.Execute(ControllerAddress, master => master.WriteMultipleRegisters(ControllerAddress, address, payload));
                    return true;
                }
                catch (ModbusSlaveOfflineException)
                {
                    return false;
                }
                catch (Exception ex)
                {
                    Log.Error($"WriteMultipleRegisters Address=0x{address:X4}, Count={values.Length}", ex);

                    return false;
                }
            }
        }
        #endregion

        #region Validation

        static void CheckValid(ushort value, ushort min, ushort max, string name)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(name, value, $"Valid range: {min}~{max}");
            }
        }

        static ushort[] ConvertWordEndian(ushort[] values)
        {
            if (!ControllerLittleEndianWord || values.Length == 0) return values;

            ushort[] converted = new ushort[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                converted[i] = SwapWordBytes(values[i]);
            }

            return converted;
        }

        static ushort SwapWordBytes(ushort value)
        {
            return (ushort)((value >> 8) | (value << 8));
        }
        #endregion
    }
}
