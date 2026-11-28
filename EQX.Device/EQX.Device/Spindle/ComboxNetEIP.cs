using EQX.Core.Common;
using EQX.Core.Communication;
using log4net;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;

namespace EQX.Device.Spindle
{
    public enum SpindleControllerModel
    {
        E3000,
        E4000,
        E2280,
        iSpeed3,
        iSpeed5,
    }
    public enum ErrorWarningOutputMode
    {
        /// <summary>
        /// Error = OFF
        /// Warning = ON
        /// Corresponds to PARAM bit0.
        /// </summary>
        ErrorOffWarningOn,

        /// <summary>
        /// Error = ON
        /// Warning = ON
        /// Corresponds to PARAM bit1.
        /// </summary>
        ErrorOnWarningOn,

        /// <summary>
        /// Error code / warning code are output on ERR1-3 and WRN1-2.
        /// Corresponds to PARAM bit2.
        /// </summary>
        ErrorWarningCode
    }

    public enum SpeedControlMode
    {
        /// <summary>
        /// P5 = Analog (SPD_SET)
        /// bit3
        /// </summary>
        Analog,

        /// <summary>
        /// P5 = Pulse (CNT_IN / UD_IN)
        /// bit4
        /// </summary>
        Pulse,

        /// <summary>
        /// P5 = Speed Point (SEL0 / SEL1)
        /// bit5
        /// </summary>
        SpeedPoint
    }

    public enum MotorSpeedCharacteristic
    {
        /// <summary>
        /// bit6 = OFF
        /// iSpeed3 : 60,000 rpm spindle
        /// </summary>
        Off,

        /// <summary>
        /// bit6 = ON
        /// iSpeed3 : 80,000 rpm spindle
        /// </summary>
        On
    }
    public struct ComboxOutputData
    {
        public ushort TypeAck;
        public ushort DataReady;

        public ushort Status1;
        public ushort Status2;

        public ushort MotorCurrent;
        public ushort Load;
        public ushort SpeedVoltage;

        public ushort Sensor1;
        public ushort Sensor2;

        public ushort SpeedPulse;

        public ushort Error1;
        public ushort Error2;
        public ushort Error3;

        public ushort Warning1;
        public ushort Warning2;
    }

    /// <summary>
    /// NSK Combox-Net EIP gateway for an E-series / iSpeed spindle controller.
    /// <para>
    /// The module is an EtherNet/IP adapter, so the four input words and the fifteen output words are
    /// exchanged as a CIP Class 1 implicit connection through <see cref="EtherNetIPCommunicator"/>:
    /// the communicator keeps sending the input words every RPI and always holds the newest output
    /// words. Writing a control bit only updates that data, there is no per-command acknowledge - a
    /// bit the controller latches on an edge has to stay set for a few RPIs, see <see cref="ResetAlarm"/>.
    /// </para>
    /// </summary>
    public class ComboxNetEIP : IHandleConnection, IIdentifier, IDisposable
    {
        public bool IsConnected => _communicator.IsConnected;
        public int Id { get; init; }
        public string Name { get; init; }
        private ushort _typeSendData;
        private ushort _paramSendData;
        private ushort _ctrlSendData;
        private ushort _speedSendData;

        /// <param name="outputAssemblyInstance">Assembly instance the module consumes (O-&gt;T), 151 per the EDS.</param>
        /// <param name="inputAssemblyInstance">Assembly instance the module produces (T-&gt;O), 101 per the EDS.</param>
        /// <param name="rpiMs">Cyclic interval of the I/O connection.</param>
        /// <param name="originatorUdpPort">Local UDP port; a second EtherNet/IP device on this PC needs another one.</param>
        /// <param name="configAssemblyInstance">Configuration assembly instance that goes into the Forward_Open path.</param>
        public ComboxNetEIP(
            int id,
            string name,
            SpindleControllerModel model,
            ErrorWarningOutputMode errorMode,
            SpeedControlMode speedMode,
            MotorSpeedCharacteristic characteristic,
            string ipAddress = "192.168.1.100",
            int port = 44818,
            byte outputAssemblyInstance = DefaultOutputAssemblyInstance,
            byte inputAssemblyInstance = DefaultInputAssemblyInstance,
            int rpiMs = 10,
            ushort originatorUdpPort = 2222,
            byte configAssemblyInstance = DefaultConfigAssemblyInstance)
        {
            Id = id;
            Name = name;
            _log = LogManager.GetLogger(Name);
            _ipAddress = ipAddress;
            _model = model;
            _characteristic = characteristic;
            _typeSendData = TypeCodes[model];
            _ctrlSendData = EmgStandbyMask;
            _paramSendData = BuildParam(
                errorMode,
                speedMode,
                characteristic);
            _speedSendData = SpeedRanges[(model, characteristic)].Min;

            _communicator = new EtherNetIPCommunicator(
                Id,
                Name,
                IPAddress.Parse(ipAddress),
                outputAssemblyInstance,
                inputAssemblyInstance,
                InputDataSize,
                OutputDataSize,
                rpiMs,
                port,
                originatorUdpPort,
                configAssemblyInstance);
        }
        #region Privates
        private readonly EtherNetIPCommunicator _communicator;
        private readonly ILog _log;
        private readonly object _writeLock = new object();
        private readonly byte[] _inputBuffer = new byte[InputDataSize];
        private string _ipAddress;

        /// <summary>TYPE, PARAM, CTRL, SPD_SET. Sent to the module (O-&gt;T).</summary>
        public const int InputDataSize = 8;

        /// <summary>TYPE_ACK .. WRN2. Produced by the module (T-&gt;O).</summary>
        public const int OutputDataSize = 30;

        /// <summary>
        /// Assembly instance the module consumes (O-&gt;T). Read from the Exclusive Owner path of
        /// COMBOX-NET.EIP_EDS.eds, "20 04 24 67 2C 97 2C 65": 0x97 = 151. The [Assembly] section of
        /// that EDS carries the two instances swapped against their names; the connection path, the
        /// Listen Only path and section 6-1 of the manual all agree on 151 for this direction.
        /// </summary>
        public const byte DefaultOutputAssemblyInstance = 151;

        /// <summary>Assembly instance the module produces (T-&gt;O). Same path: 0x65 = 101.</summary>
        public const byte DefaultInputAssemblyInstance = 101;

        /// <summary>Configuration assembly instance, zero length of config data. Same path: 0x67 = 103.</summary>
        public const byte DefaultConfigAssemblyInstance = 103;

        /// <summary>
        /// TYPE is a one-hot bit field. Exactly one bit must be set, otherwise the controller
        /// reports DATA_READY bit-0 (Set Model Abnormality) and START is disabled.
        /// </summary>
        public static readonly IReadOnlyDictionary<SpindleControllerModel, ushort> TypeCodes =
        new Dictionary<SpindleControllerModel, ushort>
        {
            { SpindleControllerModel.E3000,   1 << 0 },
            { SpindleControllerModel.E4000,   1 << 1 },
            { SpindleControllerModel.E2280,   1 << 2 },
            { SpindleControllerModel.iSpeed3, 1 << 3 },
            { SpindleControllerModel.iSpeed5, 1 << 4 },
        };

        /// <summary>
        /// Valid SPD_SET range per TYPE and PARAM bit-6, and the min-1 value one digit represents.
        /// </summary>
        private static readonly IReadOnlyDictionary<(SpindleControllerModel Model, MotorSpeedCharacteristic Characteristic), (ushort Min, ushort Max, int UnitRpm)> SpeedRanges =
        new Dictionary<(SpindleControllerModel, MotorSpeedCharacteristic), (ushort, ushort, int)>
        {
            { (SpindleControllerModel.E3000,   MotorSpeedCharacteristic.Off), (1,   60, 1000) },
            { (SpindleControllerModel.E3000,   MotorSpeedCharacteristic.On),  (1,   80, 1000) },
            { (SpindleControllerModel.E4000,   MotorSpeedCharacteristic.Off), (10, 200,  100) },
            { (SpindleControllerModel.E4000,   MotorSpeedCharacteristic.On),  (10, 400,  100) },
            { (SpindleControllerModel.E2280,   MotorSpeedCharacteristic.Off), (1,   50, 1000) },
            { (SpindleControllerModel.E2280,   MotorSpeedCharacteristic.On),  (1,   30, 1000) },
            { (SpindleControllerModel.iSpeed3, MotorSpeedCharacteristic.Off), (10, 600,  100) },
            { (SpindleControllerModel.iSpeed3, MotorSpeedCharacteristic.On),  (10, 800,  100) },
            { (SpindleControllerModel.iSpeed5, MotorSpeedCharacteristic.Off), (10, 600,  100) },
            { (SpindleControllerModel.iSpeed5, MotorSpeedCharacteristic.On),  (10, 800,  100) },
        };

        private const ushort StartMask = 1 << 0;
        private const ushort ReverseMask = 1 << 1;
        private const ushort AlarmResetMask = 1 << 2;

        /// <summary>
        /// CTRL bit-3 ON means emergency stop standing by; OFF means the emergency stop is being
        /// executed, so a zeroed CTRL word blocks START permanently.
        /// </summary>
        private const ushort EmgStandbyMask = 1 << 3;

        private readonly SpindleControllerModel _model;
        private readonly MotorSpeedCharacteristic _characteristic;

        #endregion

        public ushort MinSpeedSetting => SpeedRanges[(_model, _characteristic)].Min;
        public ushort MaxSpeedSetting => SpeedRanges[(_model, _characteristic)].Max;
        public int SpeedSettingUnitRpm => SpeedRanges[(_model, _characteristic)].UnitRpm;

        /// <summary>Newest process data produced by the module, decoded on every read.</summary>
        public ComboxOutputData Output => ParseOutputData(_communicator.ReadInputData());

        /// <summary>Underlying EtherNet/IP connection, for diagnostics and explicit messaging.</summary>
        public EtherNetIPCommunicator Communication => _communicator;

        public bool Connect()
        {
            _log.Info($"Connecting spindle {Name} at {_ipAddress}:{_communicator.Port}.");

            // Load the data before the cyclic production starts, otherwise the first frames would
            // carry TYPE = 0 (model abnormality) and CTRL = 0 (emergency stop executing).
            WriteInputData();

            if (_communicator.Connect() == false)
                return false;

            // The communicator reads the real assembly lengths from the module, so a wrong instance
            // number shows up here instead of as an out-of-range write later on.
            if (_communicator.OutputSize < InputDataSize || _communicator.InputSize < OutputDataSize)
            {
                _log.Error($"Assembly sizes of {Name} do not fit the Combox process data: the module reports " +
                           $"{_communicator.OutputSize} bytes O->T and {_communicator.InputSize} bytes T->O, " +
                           $"but {InputDataSize} / {OutputDataSize} are needed. Check the assembly instance numbers against the EDS file.");
                _communicator.Disconnect();
                return false;
            }

            return Initialize();
        }

        public bool Disconnect()
        {
            return _communicator.Disconnect();
        }

        public void Dispose()
        {
            _communicator.Dispose();
        }

        /// <summary>Waits for the next frame produced by the module.</summary>
        public bool WaitForUpdate(int timeoutMs = 100)
        {
            return _communicator.WaitForInput(timeoutMs);
        }
        #region Write InputData
        /// <summary>
        /// Puts CTRL into the idle-but-runnable state: START off, direction forward,
        /// EMG (bit-3) ON = emergency stop standing by.
        /// </summary>
        public bool Initialize()
        {
            lock (_writeLock) _ctrlSendData = EmgStandbyMask;

            return WriteInputData();
        }

        /// <summary>Sets SPD_SET in controller digits. Use <see cref="SetSpeedRpm"/> for min-1.</summary>
        public bool SetSpeed(ushort speed)
        {
            (ushort min, ushort max, _) = SpeedRanges[(_model, _characteristic)];

            if (speed < min || speed > max)
            {
                _log.Error($"SPD_SET {speed} is out of range ({min} - {max}) for {_model} with motor speed characteristic {_characteristic}.");
                return false;
            }

            lock (_writeLock) _speedSendData = speed;

            return WriteInputData();
        }

        /// <summary>Sets SPD_SET from a speed in min-1, rounded to the nearest controller digit.</summary>
        public bool SetSpeedRpm(int rpm)
        {
            int unit = SpeedSettingUnitRpm;
            int digits = (int)Math.Round(rpm / (double)unit);

            if (digits < MinSpeedSetting || digits > MaxSpeedSetting)
            {
                _log.Error($"Speed {rpm} min-1 maps to SPD_SET {digits}, outside {MinSpeedSetting} - {MaxSpeedSetting} " +
                           $"({MinSpeedSetting * unit} - {MaxSpeedSetting * unit} min-1).");
                return false;
            }

            return SetSpeed((ushort)digits);
        }

        public bool Start()
        {
            lock (_writeLock) _ctrlSendData |= StartMask;      // START = ON

            return WriteInputData();
        }

        public bool Stop()
        {
            lock (_writeLock) _ctrlSendData &= unchecked((ushort)~StartMask);   // START = OFF

            return WriteInputData();
        }

        public bool EmergencyStop()
        {
            // bit3 = OFF -> Emergency Stop
            lock (_writeLock) _ctrlSendData &= unchecked((ushort)~EmgStandbyMask);

            return WriteInputData();
        }

        public bool ReleaseEmergencyStop()
        {
            // bit3 = ON -> EMG Standby
            lock (_writeLock) _ctrlSendData |= EmgStandbyMask;

            return WriteInputData();
        }

        /// <summary>
        /// Pulses the alarm reset bit. On a cyclic connection the bit has to stay set long enough for
        /// the module to sample it; clearing it in the next frame would make the reset unreliable.
        /// </summary>
        public bool ResetAlarm(int pulseMs = 100)
        {
            lock (_writeLock) _ctrlSendData |= AlarmResetMask;

            if (WriteInputData() == false)
                return false;

            Thread.Sleep(Math.Max(pulseMs, 20));

            lock (_writeLock) _ctrlSendData &= unchecked((ushort)~AlarmResetMask);

            return WriteInputData();
        }

        public bool SetDirection(bool reverse)
        {
            lock (_writeLock)
            {
                if (reverse)
                    _ctrlSendData |= ReverseMask;
                else
                    _ctrlSendData &= unchecked((ushort)~ReverseMask);
            }

            return WriteInputData();
        }
        #endregion
        #region Get ActValue
        /// <summary>Motor speed in min-1. SPD_PULSE is scaled 10 min-1 per digit.</summary>
        public double GetActualSpeed()
        {
            return Output.SpeedPulse * 10.0;
        }

        /// <summary>Torque load in %. LOAD_DT is scaled 1 % per digit.</summary>
        public double GetLoad()
        {
            return Output.Load;
        }

        /// <summary>Motor current in mA. MOTOR_DT is scaled 10 mA per digit.</summary>
        public double GetMotorCurrent()
        {
            return Output.MotorCurrent * 10.0;
        }

        /// <summary>Motor speed derived from the analog monitor in min-1. SPD_DT is scaled 10 min-1 per digit.</summary>
        public double GetSpeedVoltage()
        {
            return Output.SpeedVoltage * 10.0;
        }

        #endregion
        #region Get Status Spindle
        /// <summary>
        /// DATA_READY = 0 means the controller accepted TYPE, PARAM and SPD_SET. The connection state
        /// is part of the answer: an all-zero frame must not read as "ready".
        /// </summary>
        public bool IsReady()
        {
            return IsConnected && Output.DataReady == 0;
        }

        /// <summary>TYPE_ACK echoes the model the controller recognised; a mismatch disables START.</summary>
        public bool IsModelAcknowledged()
        {
            return Output.TypeAck == _typeSendData;
        }

        public bool IsRunning()
        {
            return (Output.Status1 & (1 << 0)) != 0;
        }
        public bool IsReverse()
        {
            return (Output.Status1 & (1 << 1)) != 0;
        }

        public bool IsForward()
        {
            return !IsReverse();
        }
        public bool IsSpeedReached()
        {
            return (Output.Status1 & (1 << 2)) != 0;
        }
        /// <summary>Status1 bit-3 is inverted (ON = motor disconnected), so an all-zero frame must not read as connected.</summary>
        public bool IsMotorConnected()
        {
            return IsConnected && (Output.Status1 & (1 << 3)) == 0;
        }
        public bool IsAutoMode()
        {
            return (Output.Status1 & (1 << 4)) != 0;
        }
        public bool IsPowerOn()
        {
            return (Output.Status1 & (1 << 5)) != 0;
        }
        public bool IsSafetyRelay1On()
        {
            return (Output.Status1 & (1 << 6)) != 0;
        }

        public bool IsSafetyRelay2On()
        {
            return (Output.Status1 & (1 << 7)) != 0;
        }
        public bool HasAlarm()
        {
            ComboxOutputData output = Output;

            return output.Error1 != 0
                || output.Error2 != 0
                || output.Error3 != 0;
        }

        public bool HasWarning()
        {
            ComboxOutputData output = Output;

            return output.Warning1 != 0
                || output.Warning2 != 0;
        }
        #endregion

        /// <summary>
        /// Pushes TYPE / PARAM / CTRL / SPD_SET into the cyclic output data. The communicator keeps
        /// sending it every RPI, so this only has to run when one of the words changes.
        /// </summary>
        private bool WriteInputData()
        {
            lock (_writeLock)
            {
                WriteWord(_inputBuffer, 0, _typeSendData);
                WriteWord(_inputBuffer, 1, _paramSendData);
                WriteWord(_inputBuffer, 2, _ctrlSendData);
                WriteWord(_inputBuffer, 3, _speedSendData);

                return _communicator.WriteOutputData(_inputBuffer);
            }
        }

        private static void WriteWord(byte[] buffer, int wordIndex, ushort value)
        {
            buffer[wordIndex * 2] = (byte)(value & 0xFF);
            buffer[wordIndex * 2 + 1] = (byte)(value >> 8);
        }

        private static ushort ReadWord(byte[] buffer, int wordIndex)
        {
            int offset = wordIndex * 2;

            if (offset + 2 > buffer.Length) return 0;

            return (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
        }

        /// <summary>Decodes the fifteen output words. CIP process data is little-endian.</summary>
        private ComboxOutputData ParseOutputData(byte[] buffer)
        {
            if (buffer == null || buffer.Length < OutputDataSize)
            {
                _log.Error($"Output data of {Name} is {buffer?.Length ?? 0} bytes, expected {OutputDataSize}.");
                return new ComboxOutputData();
            }

            return new ComboxOutputData
            {
                TypeAck = ReadWord(buffer, 0),
                DataReady = ReadWord(buffer, 1),

                Status1 = ReadWord(buffer, 2),
                Status2 = ReadWord(buffer, 3),

                MotorCurrent = ReadWord(buffer, 4),
                Load = ReadWord(buffer, 5),

                SpeedVoltage = ReadWord(buffer, 6),

                Sensor1 = ReadWord(buffer, 7),
                Sensor2 = ReadWord(buffer, 8),

                SpeedPulse = ReadWord(buffer, 9),

                Error1 = ReadWord(buffer, 10),
                Error2 = ReadWord(buffer, 11),
                Error3 = ReadWord(buffer, 12),

                Warning1 = ReadWord(buffer, 13),
                Warning2 = ReadWord(buffer, 14),
            };
        }

        public static ushort BuildParam(
        ErrorWarningOutputMode errorLogic,
        SpeedControlMode speedMode,
        MotorSpeedCharacteristic characteristic,
        bool em3030TInUse = false)
        {
            ushort param = 0;

            //------------------------------------
            // bit0 ~ bit2 : Error Output Logic (P1)
            //------------------------------------
            switch (errorLogic)
            {
                case ErrorWarningOutputMode.ErrorOffWarningOn:
                    param |= (1 << 0);
                    break;

                case ErrorWarningOutputMode.ErrorOnWarningOn:
                    param |= (1 << 1);
                    break;

                case ErrorWarningOutputMode.ErrorWarningCode:
                    param |= (1 << 2);
                    break;
            }

            //------------------------------------
            // bit3 ~ bit5 : Speed Control Mode (P5)
            //------------------------------------
            switch (speedMode)
            {
                case SpeedControlMode.Analog:
                    param |= (1 << 3);
                    break;

                case SpeedControlMode.Pulse:
                    param |= (1 << 4);
                    break;

                case SpeedControlMode.SpeedPoint:
                    param |= (1 << 5);
                    break;
            }

            //------------------------------------
            // bit6 : Motor Speed Characteristics
            //------------------------------------
            if (characteristic == MotorSpeedCharacteristic.On)
            {
                param |= (1 << 6);
            }
            //------------------------------------
            // bit7 : EM-3030T selection, only when E3000 controller is in use
            //------------------------------------
            if (em3030TInUse)
            {
                param |= 1 << 7;
            }
            return param;
        }
    }
}
