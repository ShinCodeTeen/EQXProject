using System.Runtime.InteropServices;

namespace EQX.Motion
{
    /// <summary>
    /// FASTECH Ezi-SPEED EtherCAT drive (ESD-EC / ESD-EC-CD) on an Ajinextek EtherCAT master board, in
    /// Profile Velocity mode over the PDO pair 1603h / 1A03h, driven through the AXL EtherCAT functions
    /// instead of the DIO module functions of <see cref="EziSpeedDIO"/>:
    /// <br/>- PDO: AxlECatReadPdoInputEx / AxlECatReadPdoOutputEx / AxlECatWritePdoOutputEx, each object at
    /// the bit offset AxlECatReadPdoBitOffsetInfo gives for its PDO entry.
    /// <br/>- SDO: AxlECatReadSdoEx / AxlECatWriteSdoEx, for the objects that are not in the PDO (6072h,
    /// 607Fh, 6085h, 1010h).
    /// <br/>- Only the "Ex" (board number) functions work on this hardware board; the plain ones return
    /// 1061 (RTOS open error).
    /// <code>
    /// RxPDO 1603h (entry, object, bits)          TxPDO 1A03h (entry, object, bits)
    /// 0  6040h Control Word         16           0  6041h Status Word           16
    /// 1  60FFh Target Velocity      32           1  606Ch Velocity Actual       32
    /// 2  6083h Profile Acceleration 32           2  60FDh Digital Inputs        32
    /// 3  6084h Profile Deceleration 32           3  603Fh Error Code            16
    /// 4  60FEh:1 Physical Outputs   32           4  6061h Mode of Op. Display    8
    /// 5  6060h Modes of Operation    8
    /// </code>
    /// An object mapped in the RxPDO is overwritten by the master every cycle, so 6060h, 6083h and 6084h
    /// go through the PDO here; writing them over SDO would not last.
    /// <br/>Each object is written in one call, so a 32-bit value never reaches the drive half written.
    /// <br/>
    /// <br/>Use: <see cref="Connect"/>, <see cref="Initialization"/>, <see cref="MotionOn"/>, then
    /// <see cref="MoveJog"/> (or <see cref="SetSpeed"/> + <see cref="Start"/>) and <see cref="Stop"/>.
    /// <br/>Source: Manual "[EtherCAT][Ezi-SPEED] BLDC Motor Speed Control System 260720", chapters 3.1.1
    /// (PV quick start), 4.3.2 (drive state machine), 4.3.4 (PV mode) and 5 (object dictionary).
    /// </summary>
    public class EziSpeedEtherCAT : IDisposable
    {
        #region Enums
        /// <summary>CiA402 drive state decoded from the Status Word, manual 4.3.2.</summary>
        public enum DriveState
        {
            Unknown,
            NotReadyToSwitchOn,
            SwitchOnDisabled,
            ReadyToSwitchOn,
            SwitchedOn,
            OperationEnabled,
            QuickStopActive,
            FaultReactionActive,
            Fault,
        }
        #endregion

        #region Constructor(s)
        /// <param name="id">Device id inside the application.</param>
        /// <param name="name">Display name.</param>
        /// <param name="stationAddress">EtherCAT station address of the drive (EzConfig, Node Information).
        /// See <see cref="FindStations"/>.</param>
        public EziSpeedEtherCAT(int id, string name, uint stationAddress)
        {
            Id = id;
            Name = name;
            StationAddress = stationAddress;
        }
        #endregion

        #region Properties
        public int Id { get; init; }
        public string Name { get; init; }

        /// <summary>EtherCAT station address of the drive.</summary>
        public uint StationAddress { get; init; }

        /// <summary>Roller / gear data of the conveyor, from ConveyorConfig, to convert belt mm/s to motor r/min.</summary>
        public ConveyorSetting Setting { get; init; } = new ConveyorSetting();

        /// <summary>Start bit of the drive's inputs in the process image, found by <see cref="Connect"/>.</summary>
        public uint InputBitOffset => inputOffsets[0];

        /// <summary>Start bit of the drive's outputs in the process image, found by <see cref="Connect"/>.</summary>
        public uint OutputBitOffset => outputOffsets[0];

        /// <summary><see cref="Connect"/> succeeded and the AXL library is still open.</summary>
        public bool IsConnected => isConnected && AXL.AxlIsOpened() == 1;

        /// <summary><see cref="Initialization"/> succeeded: PV mode, acceleration and deceleration are set.</summary>
        public bool IsInitialized { get; private set; }

        /// <summary>Why the last call returned false.</summary>
        public string LastError { get; private set; } = string.Empty;

        /// <summary>Time limit for every wait on the drive, milliseconds.</summary>
        public int TimeoutMs { get; set; } = 1000;

        /// <summary>Work speed of <see cref="Start"/>, r/min. The sign comes from <see cref="IsCw"/>.</summary>
        public int Speed { get; private set; } = 1000;

        /// <summary>Direction of <see cref="Start"/>: true is forward (positive 60FFh).</summary>
        public bool IsCw { get; private set; } = true;

        /// <summary>Profile acceleration 6083h, r/min per second.</summary>
        public int Acceleration { get; private set; } = 2000;

        /// <summary>Profile deceleration 6084h, r/min per second.</summary>
        public int Deceleration { get; private set; } = 2000;

        /// <summary>Last value written to Target Velocity 60FFh, r/min.</summary>
        public int CommandVelocity { get; private set; }

        // Values below are refreshed by UpdateStatus, and by the monitor when it runs.

        /// <summary>6041h.</summary>
        public ushort StatusWord { get; private set; }

        /// <summary>6061h. 3 while the drive is in Profile Velocity mode.</summary>
        public int ModeDisplay { get; private set; }

        /// <summary>606Ch, r/min, signed by the running direction.</summary>
        public int ActualVelocity { get; private set; }

        /// <summary>60FDh raw bits (user inputs).</summary>
        public uint DigitalInputs { get; private set; }

        /// <summary>603Fh. 0 while no error or warning is active.</summary>
        public ushort ErrorCode { get; private set; }

        public DriveState State => DecodeState(StatusWord);

        /// <summary>Operation Enabled: the motor is powered and follows 60FFh.</summary>
        public bool IsMotionOn => State == DriveState.OperationEnabled;

        public bool IsAlarm => (StatusWord & SwFault) != 0;
        public bool IsWarning => (StatusWord & SwWarning) != 0;

        /// <summary>The drive is processing the Control Word.</summary>
        public bool IsRemote => (StatusWord & SwRemote) != 0;

        /// <summary>The motor runs at the target velocity.</summary>
        public bool IsTargetReached => (StatusWord & SwTargetReached) != 0;

        /// <summary>The motor turns.</summary>
        public bool IsMotioning => (StatusWord & SwSpeedZero) == 0;

        /// <summary>Target over Max Profile Velocity (607Fh), or the torque limit holds the speed down.</summary>
        public bool IsInternalLimit => (StatusWord & SwInternalLimit) != 0;
        #endregion

        #region Public Methods
        /// <summary>
        /// Lists the stations whose PDO layout is the drive's (5 input entries / 104 bits, 6 output
        /// entries / 152 bits), in station order, which is ring order. AXL must be open.
        /// </summary>
        public static List<uint> FindStations()
        {
            List<uint> stations = new List<uint>();

            for (uint station = 0; station < MaxStationAddress; station++)
            {
                if (ReadPdoOffsets(station) != null) stations.Add(station);
            }

            return stations;
        }

        /// <summary>
        /// Opens AXL when nobody has yet, finds the bit offset of every PDO entry of the station, and
        /// loads the current output image so later writes keep what is already there.
        /// </summary>
        public bool Connect()
        {
            lock (lockObject)
            {
                if (AXL.AxlIsOpened() != 1 && (AXT_FUNC_RESULT)AXL.AxlOpen(7) != AXT_FUNC_RESULT.AXT_RT_SUCCESS)
                {
                    return Fail("AxlOpen failed.");
                }

                if (ReadPdoOffsets(StationAddress) is not (uint[] inputs, uint[] outputs))
                {
                    return Fail($"Station {StationAddress} has no Ezi-SPEED PV PDO layout.");
                }
                inputOffsets = inputs;
                outputOffsets = outputs;

                if (ReadOutputImage(outputImage) == false) return Fail("Reading the output image failed.");

                CommandVelocity = BitConverter.ToInt32(outputImage, OutByteTargetVelocity);

                isConnected = true;
            }

            return UpdateStatus();
        }

        /// <summary>Stops the monitor. The drive keeps its last command; AXL stays open for the other devices.</summary>
        public bool Disconnect()
        {
            StopMonitor();

            isConnected = false;
            IsInitialized = false;
            return true;
        }

        /// <summary>
        /// Target velocity 0, profile acceleration and deceleration, then Profile Velocity mode, and
        /// waits for 6061h = 3.
        /// <br/>The output image starts at zero, and 0 is neither a valid mode (Not Set) nor a valid
        /// acceleration (range 1 ~), so this must run before <see cref="MotionOn"/>.
        /// </summary>
        public bool Initialization()
        {
            if (isConnected == false) return Fail("Connect first.");

            lock (lockObject)
            {
                if (WriteObject(OutEntryTargetVelocity, 0) == false) return false;
                if (WriteObject(OutEntryProfileAcceleration, (uint)Acceleration) == false) return false;
                if (WriteObject(OutEntryProfileDeceleration, (uint)Deceleration) == false) return false;
                if (WriteObject(OutEntryModesOfOperation, ModeProfileVelocity) == false) return false;
                CommandVelocity = 0;

                // AxlECatWritePdoOutputEx has been seen to return success without touching the image
                byte[] readBack = new byte[OutputByteCount];
                if (ReadOutputImage(readBack) == false) return Fail("Reading the output image back failed.");

                if (readBack.AsSpan().SequenceEqual(outputImage) == false)
                {
                    return Fail($"The output image did not take the write. Written [{ToHex(outputImage)}], " +
                                $"read back [{ToHex(readBack)}], output bit offset {OutputBitOffset}.");
                }
            }

            // The drive changes mode only once the motor stands still (manual 4.3.1)
            if (WaitFor(() => ModeDisplay == ModeProfileVelocity) == false)
            {
                return Fail($"6061h stays {ModeDisplay}, expected {ModeProfileVelocity}. Station {StationAddress}, " +
                            $"IN [{ToHex(ReadInputBytes())}], OUT [{ToHex(ReadOutputBytes())}], {ReadSdoStatus()}.");
            }

            IsInitialized = true;
            return true;
        }

        /// <summary>
        /// Clears a fault if there is one, then brings the drive to Operation Enabled.
        /// <br/>Tries the single Enable Operation command first (manual: transitions 3+4 in one step),
        /// and falls back on Shutdown, Switch On, Enable Operation when automatic transition 2 is off
        /// (2030h sub 2).
        /// </summary>
        public bool MotionOn()
        {
            if (IsInitialized == false) return Fail("Initialization first.");

            UpdateStatus();
            if (IsMotionOn) return true;

            if (IsAlarm && AlarmReset() == false) return false;

            if (WriteControlWord(CwEnableOperation) == false) return false;
            if (WaitFor(() => IsMotionOn, 500)) return true;

            if (WriteControlWord(CwShutdown) == false) return false;
            if (WaitFor(() => State == DriveState.ReadyToSwitchOn) == false) return Fail($"Shutdown: drive stays {State}.");

            if (WriteControlWord(CwSwitchOn) == false) return false;
            if (WaitFor(() => State == DriveState.SwitchedOn) == false) return Fail($"Switch On: drive stays {State}.");

            if (WriteControlWord(CwEnableOperation) == false) return false;
            if (WaitFor(() => IsMotionOn) == false) return Fail($"Enable Operation: drive stays {State}.");

            return true;
        }

        /// <summary>Ramps down to a stop on <see cref="Deceleration"/>, then turns the motor power off.</summary>
        public bool MotionOff()
        {
            if (isConnected == false) return true;

            Stop();
            WaitFor(() => IsMotioning == false);

            return WriteControlWord(CwShutdown);
        }

        /// <summary>
        /// Runs at <paramref name="speed"/> r/min in the given direction, on the profile ramp. Calling it
        /// again while running changes the speed on the fly.
        /// </summary>
        public bool MoveJog(int speed, bool isForward)
        {
            speed = Math.Abs(speed);
            return MoveVelocity(isForward ? speed : -speed);
        }

        /// <summary>Runs at <see cref="Speed"/> in the direction of <see cref="IsCw"/>.</summary>
        public bool Start() => MoveJog(Speed, IsCw);

        /// <summary>
        /// false: decelerates to a stop on <see cref="Deceleration"/>, the drive stays enabled.
        /// <br/>true: Quick Stop on 6085h; the drive leaves Operation Enabled, call <see cref="MotionOn"/> to run again.
        /// </summary>
        public bool Stop(bool forceStop = false) => forceStop ? WriteControlWord(CwQuickStop) : MoveVelocity(0);

        /// <summary>
        /// Rising edge on Fault Reset (6040h bit 7). The drive lands in Switch On Disabled, so call
        /// <see cref="MotionOn"/> afterwards. Remove the cause of the alarm first.
        /// </summary>
        public bool AlarmReset()
        {
            if (WriteControlWord(CwDisableVoltage) == false) return false;
            Thread.Sleep(20);
            if (WriteControlWord(CwFaultReset) == false) return false;

            bool cleared = WaitFor(() => IsAlarm == false);

            WriteControlWord(CwDisableVoltage);

            return cleared ? true : Fail($"Fault stays, error code 0x{ErrorCode:X4}.");
        }

        /// <summary>Sets the work speed of <see cref="Start"/>, r/min. Applies at the next Start.</summary>
        public void SetSpeed(int speed) => Speed = Math.Abs(speed);

        /// <summary>Sets the direction of <see cref="Start"/>. Applies at the next Start.</summary>
        public void SetDirection(bool isCw) => IsCw = isCw;

        /// <summary>
        /// Sets the profile acceleration 6083h, r/min per second (range 1 ~). Written straight away when
        /// the drive is initialized.
        /// </summary>
        public bool SetAcceleration(int acceleration)
        {
            Acceleration = Math.Max(acceleration, 1);

            if (IsInitialized == false) return true;
            lock (lockObject) return WriteObject(OutEntryProfileAcceleration, (uint)Acceleration);
        }

        /// <summary>Sets the profile deceleration 6084h, r/min per second (range 1 ~).</summary>
        public bool SetDeceleration(int deceleration)
        {
            Deceleration = Math.Max(deceleration, 1);

            if (IsInitialized == false) return true;
            lock (lockObject) return WriteObject(OutEntryProfileDeceleration, (uint)Deceleration);
        }

        /// <summary>
        /// Halt (6040h bit 8): true stops the motor as Halt Option Code (605Dh) says and keeps the target
        /// velocity; false resumes it.
        /// </summary>
        public bool Halt(bool on)
        {
            lock (lockObject)
            {
                ushort cw = CurrentControlWord;
                cw = on ? (ushort)(cw | CwHalt) : (ushort)(cw & ~CwHalt);
                return WriteObject(OutEntryControlWord, cw);
            }
        }

        /// <summary>User output 0 or 1 of the drive (60FEh:1 bit 16 / 17, the bits 60FEh:2 enables by default).</summary>
        public bool SetUserOutput(int index, bool on)
        {
            if (index < 0 || index > 1) return Fail("User output index is 0 or 1.");

            lock (lockObject)
            {
                uint mask = 1u << (16 + index);
                uint value = BitConverter.ToUInt32(outputImage, OutBytePhysicalOutputs);
                value = on ? value | mask : value & ~mask;

                return WriteObject(OutEntryPhysicalOutputs, value);
            }
        }

        /// <summary>Max Torque 6072h over SDO, x 0.1 % (0 ~ 2000, 2000 = 200 %). RAM only, see <see cref="StoreParameters"/>.</summary>
        public bool SetMaxTorque(int torque) => WriteSdo(0x6072, 0, (uint)Math.Clamp(torque, 0, 2000), 2);

        /// <summary>Max Profile Velocity 607Fh over SDO, r/min. 60FFh above it is clamped by the drive.</summary>
        public bool SetMaxProfileVelocity(int velocity) => WriteSdo(0x607F, 0, (uint)Math.Max(velocity, 0), 4);

        /// <summary>Quick Stop Deceleration 6085h over SDO, r/min per second, used by <see cref="Stop"/>(true).</summary>
        public bool SetQuickStopDeceleration(int deceleration) => WriteSdo(0x6085, 0, (uint)Math.Max(deceleration, 1), 4);

        /// <summary>
        /// Saves the storable objects from RAM to EEPROM (1010h sub 1 = "save"). The EEPROM takes about
        /// 100,000 writes, so call it after a setting change, not in a cycle.
        /// </summary>
        public bool StoreParameters() => WriteSdo(0x1010, 1, 0x65766173, 4);

        /// <summary>Writes an object over SDO, <paramref name="byteLength"/> = 1, 2 or 4 by its data type.</summary>
        public bool WriteSdo(ushort index, byte subIndex, uint value, int byteLength)
        {
            byte[] data = BitConverter.GetBytes(value).AsSpan(0, byteLength).ToArray();

            uint retCode = CAXDev.AxlECatWriteSdoEx(BoardNo, StationAddress, index, subIndex, data, (uint)byteLength);
            if ((AXT_FUNC_RESULT)retCode != AXT_FUNC_RESULT.AXT_RT_SUCCESS)
            {
                return Fail($"SDO write {index:X4}h:{subIndex} = {value} failed, rc {retCode}.");
            }

            return true;
        }

        /// <summary>Reads an object over SDO, <paramref name="byteLength"/> = 1, 2 or 4 by its data type.</summary>
        public bool ReadSdo(ushort index, byte subIndex, int byteLength, out uint value)
        {
            byte[] data = new byte[4];
            uint length = 0;
            value = 0;

            uint retCode = CAXDev.AxlECatReadSdoEx(BoardNo, StationAddress, index, subIndex, data, (uint)byteLength, ref length);
            if ((AXT_FUNC_RESULT)retCode != AXT_FUNC_RESULT.AXT_RT_SUCCESS)
            {
                return Fail($"SDO read {index:X4}h:{subIndex} failed, rc {retCode}.");
            }

            value = BitConverter.ToUInt32(data, 0);
            return true;
        }

        /// <summary>Reads the whole input image into the status properties.</summary>
        public bool UpdateStatus()
        {
            if (isConnected == false) return false;

            byte[] image = new byte[InputByteCount];

            lock (lockObject)
            {
                uint retCode = CAXDev.AxlECatReadPdoInputEx(BoardNo, InputBitOffset, InputBitCount, image);
                if ((AXT_FUNC_RESULT)retCode != AXT_FUNC_RESULT.AXT_RT_SUCCESS) return Fail("Reading the input image failed.");

                StatusWord = BitConverter.ToUInt16(image, InByteStatusWord);
                ActualVelocity = BitConverter.ToInt32(image, InByteVelocityActual);
                DigitalInputs = BitConverter.ToUInt32(image, InByteDigitalInputs);
                ErrorCode = BitConverter.ToUInt16(image, InByteErrorCode);
                ModeDisplay = (sbyte)image[InByteModeDisplay];
            }

            return true;
        }

        /// <summary>The 13 input bytes, byte 0 first: bytes 0-1 are 6041h and byte 12 is 6061h.</summary>
        public byte[] ReadInputBytes()
        {
            byte[] bytes = new byte[InputByteCount];
            lock (lockObject) CAXDev.AxlECatReadPdoInputEx(BoardNo, InputBitOffset, InputBitCount, bytes);
            return bytes;
        }

        /// <summary>The 19 output bytes as the process image holds them, byte 0 first. Byte 18 is 6060h.</summary>
        public byte[] ReadOutputBytes()
        {
            byte[] bytes = new byte[OutputByteCount];
            lock (lockObject) ReadOutputImage(bytes);
            return bytes;
        }

        public static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace('-', ' ');

        /// <summary>Polls <see cref="UpdateStatus"/> in the background.</summary>
        /// <param name="intervalMs">Poll period, milliseconds.</param>
        public void StartMonitor(int intervalMs = 50)
        {
            if (monitor != null) return;

            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;

            monitor = Task.Run(async () =>
            {
                while (token.IsCancellationRequested == false)
                {
                    try { UpdateStatus(); } catch { }

                    try { await Task.Delay(intervalMs, token); }
                    catch (OperationCanceledException) { break; }
                }
            }, token);
        }

        public void StopMonitor()
        {
            if (monitor == null) return;

            cts?.Cancel();
            try { monitor.Wait(TimeSpan.FromSeconds(1)); } catch { }

            cts?.Dispose();
            cts = null;
            monitor = null;
        }

        /// <summary>Ramps the motor down and turns it off, then <see cref="Disconnect"/>.</summary>
        public void Dispose()
        {
            try { MotionOff(); } catch { }

            Disconnect();
        }

        public override string ToString() => Name;
        #endregion

        #region Privates
        /// <summary>Input bits of the station, TxPDO 1A03h.</summary>
        private const int InputBitCount = 104;
        private const int InputByteCount = InputBitCount / 8;

        /// <summary>Output bits of the station, RxPDO 1603h.</summary>
        private const int OutputBitCount = 152;
        private const int OutputByteCount = OutputBitCount / 8;

        // Bit length of every PDO entry, in mapping order. Also how a drive station is told apart.
        private static readonly uint[] InputEntryBits = { 16, 32, 32, 16, 8 };
        private static readonly uint[] OutputEntryBits = { 16, 32, 32, 32, 32, 8 };

        // RxPDO entries
        private const int OutEntryControlWord = 0;
        private const int OutEntryTargetVelocity = 1;
        private const int OutEntryProfileAcceleration = 2;
        private const int OutEntryProfileDeceleration = 3;
        private const int OutEntryPhysicalOutputs = 4;
        private const int OutEntryModesOfOperation = 5;

        // Byte of each RxPDO entry inside outputImage, and of each TxPDO entry inside the input image
        private static readonly int[] OutEntryByte = { 0, 2, 6, 10, 14, 18 };
        private const int OutByteTargetVelocity = 2;
        private const int OutBytePhysicalOutputs = 14;

        private const int InByteStatusWord = 0;
        private const int InByteVelocityActual = 2;
        private const int InByteDigitalInputs = 6;
        private const int InByteErrorCode = 10;
        private const int InByteModeDisplay = 12;

        // 6060h value for Profile Velocity mode
        private const int ModeProfileVelocity = 3;

        // Control Word commands, manual 4.3.2
        private const ushort CwDisableVoltage = 0x0000;
        private const ushort CwQuickStop = 0x0002;
        private const ushort CwShutdown = 0x0006;
        private const ushort CwSwitchOn = 0x0007;
        private const ushort CwEnableOperation = 0x000F;
        private const ushort CwFaultReset = 0x0080;
        private const ushort CwHalt = 0x0100;

        // Status Word bits
        private const ushort SwFault = 0x0008;
        private const ushort SwWarning = 0x0080;
        private const ushort SwRemote = 0x0200;
        private const ushort SwTargetReached = 0x0400;
        private const ushort SwInternalLimit = 0x0800;
        private const ushort SwSpeedZero = 0x1000;

        // Station addresses probed by FindStations
        private const uint MaxStationAddress = 1300;

        private const int BoardNo = 0;

        private readonly object lockObject = new object();

        /// <summary>Copy of the 19 output bytes, laid out like the RxPDO, so a write never has to read back first.</summary>
        private readonly byte[] outputImage = new byte[OutputByteCount];

        /// <summary>Bit offset in the process image of every PDO entry, from AxlECatReadPdoBitOffsetInfo.</summary>
        private uint[] inputOffsets = new uint[InputEntryBits.Length];
        private uint[] outputOffsets = new uint[OutputEntryBits.Length];

        private volatile bool isConnected;

        private Task? monitor;
        private CancellationTokenSource? cts;

        private ushort CurrentControlWord => BitConverter.ToUInt16(outputImage, OutEntryByte[OutEntryControlWord]);

        /// <summary>
        /// Bit offset of every input and output PDO entry of the station when its layout is the drive's,
        /// else null.
        /// <br/>AxlECatReadPdoBitOffsetInfo points the two fields of the struct at arrays of its own (it
        /// overwrites the pointers, it does not fill caller buffers), so they are read after the call.
        /// </summary>
        private static (uint[] Inputs, uint[] Outputs)? ReadPdoOffsets(uint station)
        {
            PdoOffsetData offsetData = new PdoOffsetData();
            uint inputCount = 0, outputCount = 0;

            uint retCode = CAXDev.AxlECatReadPdoBitOffsetInfo(BoardNo, station, ref offsetData, ref inputCount, ref outputCount);
            if ((AXT_FUNC_RESULT)retCode != AXT_FUNC_RESULT.AXT_RT_SUCCESS) return null;
            if (inputCount != InputEntryBits.Length || outputCount != OutputEntryBits.Length) return null;
            if (offsetData.InputOffs == IntPtr.Zero || offsetData.OutputOffs == IntPtr.Zero) return null;

            uint[]? inputs = ReadEntries(offsetData.InputOffs, InputEntryBits);
            uint[]? outputs = ReadEntries(offsetData.OutputOffs, OutputEntryBits);

            return inputs != null && outputs != null ? (inputs, outputs) : null;

            static uint[]? ReadEntries(IntPtr entries, uint[] expectedBits)
            {
                // PdoOffset: { dwBitOffset, dwBitOffsetLength }
                uint[] offsets = new uint[expectedBits.Length];
                for (int i = 0; i < expectedBits.Length; i++)
                {
                    offsets[i] = (uint)Marshal.ReadInt32(entries, i * 8);
                    if ((uint)Marshal.ReadInt32(entries, i * 8 + 4) != expectedBits[i]) return null;
                }
                return offsets;
            }
        }

        /// <summary>Reads the 6 RxPDO entries back from the process image into <paramref name="image"/>. Caller holds the lock.</summary>
        private bool ReadOutputImage(byte[] image)
        {
            for (int entry = 0; entry < OutputEntryBits.Length; entry++)
            {
                byte[] data = new byte[OutputEntryBits[entry] / 8];

                uint retCode = CAXDev.AxlECatReadPdoOutputEx(BoardNo, outputOffsets[entry], OutputEntryBits[entry], data);
                if ((AXT_FUNC_RESULT)retCode != AXT_FUNC_RESULT.AXT_RT_SUCCESS) return false;

                data.CopyTo(image, OutEntryByte[entry]);
            }

            return true;
        }

        /// <summary>6040h / 6060h / 6041h / 6061h over SDO, the drive's own view, for the Initialization error message.</summary>
        private string ReadSdoStatus()
        {
            string lastError = LastError;

            string text = ReadSdo(0x6040, 0, 2, out uint cw) && ReadSdo(0x6060, 0, 1, out uint mode) &&
                          ReadSdo(0x6041, 0, 2, out uint sw) && ReadSdo(0x6061, 0, 1, out uint modeDisplay)
                ? $"SDO: 6040h = 0x{cw:X4}, 6060h = {(sbyte)mode}, 6041h = 0x{sw:X4}, 6061h = {(sbyte)modeDisplay}"
                : $"SDO: {LastError}";

            LastError = lastError;
            return text;
        }

        /// <summary>Signed Target Velocity, r/min: positive forward, negative reverse, 0 decelerates to a stop.</summary>
        private bool MoveVelocity(int velocity)
        {
            if (IsInitialized == false) return Fail("Initialization first.");

            lock (lockObject)
            {
                if ((CurrentControlWord & CwHalt) != 0 &&
                    WriteObject(OutEntryControlWord, (ushort)(CurrentControlWord & ~CwHalt)) == false)
                {
                    return false;
                }

                // One 32-bit write, so no half-written velocity on a change of sign
                if (WriteObject(OutEntryTargetVelocity, (uint)velocity) == false) return false;

                CommandVelocity = velocity;
                return true;
            }
        }

        private bool WriteControlWord(ushort cw)
        {
            lock (lockObject)
            {
                // Halt belongs to MoveVelocity / Halt, a state command keeps it
                cw |= (ushort)(CurrentControlWord & CwHalt);
                return WriteObject(OutEntryControlWord, cw);
            }
        }

        /// <summary>Writes one RxPDO entry, the low bytes of <paramref name="value"/> by its bit length. Caller holds the lock.</summary>
        private bool WriteObject(int entry, uint value)
        {
            int byteLength = (int)OutputEntryBits[entry] / 8;
            byte[] data = BitConverter.GetBytes(value).AsSpan(0, byteLength).ToArray();

            uint retCode = CAXDev.AxlECatWritePdoOutputEx(BoardNo, outputOffsets[entry], OutputEntryBits[entry], data);
            if ((AXT_FUNC_RESULT)retCode != AXT_FUNC_RESULT.AXT_RT_SUCCESS)
            {
                return Fail($"Writing RxPDO entry {entry} (bit {outputOffsets[entry]}) failed, rc {retCode}.");
            }

            data.CopyTo(outputImage, OutEntryByte[entry]);
            return true;
        }

        private bool WaitFor(Func<bool> condition, int timeoutMs = -1)
        {
            if (timeoutMs < 0) timeoutMs = TimeoutMs;

            int start = Environment.TickCount;
            while (true)
            {
                if (UpdateStatus() && condition()) return true;
                if (Environment.TickCount - start > timeoutMs) return false;

                Thread.Sleep(10);
            }
        }

        private static DriveState DecodeState(ushort sw)
        {
            // Manual 4.3.2 (b) State Indication
            if ((sw & 0x4F) == 0x00) return DriveState.NotReadyToSwitchOn;
            if ((sw & 0x4F) == 0x40) return DriveState.SwitchOnDisabled;
            if ((sw & 0x6F) == 0x21) return DriveState.ReadyToSwitchOn;
            if ((sw & 0x6F) == 0x23) return DriveState.SwitchedOn;
            if ((sw & 0x6F) == 0x27) return DriveState.OperationEnabled;
            if ((sw & 0x6F) == 0x07) return DriveState.QuickStopActive;
            if ((sw & 0x4F) == 0x0F) return DriveState.FaultReactionActive;
            if ((sw & 0x4F) == 0x08) return DriveState.Fault;
            return DriveState.Unknown;
        }

        private bool Fail(string message)
        {
            LastError = $"{Name}: {message}";
            return false;
        }
        #endregion
    }
}
