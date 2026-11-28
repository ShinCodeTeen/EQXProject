using EQX.Core.Common;
using log4net;
using System.Diagnostics;
using System.IO.Ports;

namespace EQX.Device.FanFilter
{
    /// <summary>
    /// Process value, alarm and setting value of one ICU (Individual Control Unit),
    /// which drives one FFU (Fan Filter Unit).
    /// </summary>
    public class IcuStatus
    {
        /// <summary>ICU address, 1..32.</summary>
        public int Id { get; init; }
        /// <summary>Current fan speed in rpm (PV x 10).</summary>
        public int Rpm { get; init; }
        /// <summary>Setting fan speed in rpm (SV x 10).</summary>
        public int SettingRpm { get; init; }
        /// <summary>Raw alarm byte.</summary>
        public byte Alarm { get; init; }

        /// <summary>Bit 7: communication with the ICU is normal.</summary>
        public bool IsConnected => (Alarm & 0x80) != 0;
        /// <summary>Bit 0: the ICU is under Local control, so it ignores any setting value from the host.</summary>
        public bool IsLocal => (Alarm & 0x01) != 0;
        /// <summary>Bit 1: power off alarm.</summary>
        public bool IsPowerOff => (Alarm & 0x02) != 0;
        /// <summary>Bit 5: over current alarm.</summary>
        public bool IsOverCurrent => (Alarm & 0x20) != 0;
        /// <summary>Bit 6: motor alarm.</summary>
        public bool IsMotorAlarm => (Alarm & 0x40) != 0;

        public bool HasAlarm => IsConnected == false || IsPowerOff || IsOverCurrent || IsMotorAlarm;

        public override string ToString()
        {
            return $"ICU{Id:D2} PV={Rpm}rpm SV={SettingRpm}rpm ALARM=0x{Alarm:X2}";
        }
    }

    /// <summary>
    /// LV32-BLDC fan filter controller (Local Viewer 32). Monitors and drives up to 32 ICUs,
    /// one FFU each, over a 2 wire half duplex RS485 line using the LV32-BLDC host protocol.
    /// <br/>Owns its own port instead of a SerialCommunicator: the protocol is binary and every
    /// frame byte carries the high bit, which SerialCommunicator.Read would destroy by decoding
    /// the buffer as text. The line is opened at the 9600 bps, 8N1 the protocol mandates.
    /// </summary>
    public class LV32_BLDC : IHandleConnection, IIdentifier
    {
        #region Constructor(s)
        /// <param name="id">Device id inside the application.</param>
        /// <param name="name">Device name.</param>
        /// <param name="comPort">RS485 port, for example COM4. The protocol fixes it to 9600 bps, 8N1.</param>
        /// <param name="lv32Id">LV32 address set on the ID switch at the back of the unit, 1..32.</param>
        public LV32_BLDC(int id, string name, string comPort, int lv32Id = 1)
        {
            Id = id;
            Name = name;
            Lv32Id = lv32Id;

            _comPort = comPort;
            _log = LogManager.GetLogger(name);
        }
        #endregion

        #region Properties
        public int Id { get; set; }
        public string Name { get; set; }
        public bool IsConnected => _serialPort != null && _serialPort.IsOpen;

        /// <summary>RS485 port of the line, as passed to the constructor.</summary>
        public string ComPort => _comPort;

        /// <summary>LV32 address set on the ID switch at the back of the unit, 1..32.</summary>
        public int Lv32Id { get; set; }

        /// <summary>
        /// Time to wait for a complete response frame, in milliseconds. A full 32 ICU block
        /// is 135 bytes, which already takes about 140 ms on the wire at 9600 bps.
        /// </summary>
        public int ResponseTimeout { get; set; } = 1000;

        /// <summary>
        /// Why the last transaction failed, with the raw bytes sent and received, or empty when it
        /// succeeded. "0 byte" points at the line (port, wiring, LV32 ID); bytes that never form a
        /// valid frame point at the framing.
        /// </summary>
        public string LastError { get; private set; } = string.Empty;

        /// <summary>Highest speed the protocol can request, in rpm (SV 140).</summary>
        public const int MaxRpm = 1400;
        #endregion

        #region Method(s)
        public bool Connect()
        {
            if (IsConnected) return true;

            try
            {
                _serialPort ??= new SerialPort(_comPort, BaudRate, Parity.None, DataBits, StopBits.One);
                _serialPort.Open();

                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool Disconnect()
        {
            if (IsConnected == false) return true;

            try
            {
                _serialPort!.Close();
            }
            catch { }

            return true;
        }

        /// <summary>
        /// Reads the process value, alarm and setting value of every ICU in the range.
        /// </summary>
        /// <returns>One entry per ICU, in address order, or null when the transaction failed.</returns>
        public IReadOnlyList<IcuStatus>? ReadStatus(int startIcuId, int endIcuId)
        {
            if (IsRangeValid(startIcuId, endIcuId) == false) return null;

            // STX + MODE1 + MODE2 + LV32_ID + DPU_ID + (ID, PV, ALARM, SV) * n + CHECK SUM + ETX
            int icuCount = endIcuId - startIcuId + 1;
            byte[]? response = Transaction(
                BuildFrame(BlockRead, PvAlarmSv, Address(Lv32Id), DpuId, Address(startIcuId), Address(endIcuId)),
                7 + (4 * icuCount),
                BlockRead, PvAlarmSv);

            if (response == null) return null;

            return ParseStatus(response, icuCount);
        }

        /// <summary>
        /// Reads the process value, alarm and setting value of a single ICU.
        /// </summary>
        public IcuStatus? ReadStatus(int icuId)
        {
            return ReadStatus(icuId, icuId)?.FirstOrDefault();
        }

        /// <summary>
        /// Changes the setting value of every ICU in the range. The speed is rounded to the
        /// nearest 10 rpm and clamped to 0..<see cref="MaxRpm"/>; 0 stops the fans.
        /// An ICU under Local control ignores the command.
        /// </summary>
        public bool SetSpeed(int startIcuId, int endIcuId, int rpm)
        {
            if (IsRangeValid(startIcuId, endIcuId) == false) return false;

            // STX + MODE1 + MODE2 + LV32_ID + DPU_ID + START + END + FLAG OK + CHECK SUM + ETX
            byte[]? response = Transaction(
                BuildFrame(UnitCommand, CommandRpm, Address(Lv32Id), DpuId,
                           Address(startIcuId), Address(endIcuId), ToSettingValue(rpm)),
                10,
                UnitCommand, CommandRpm);

            if (response == null) return false;
            if (response[7] == FlagOk) return true;

            LastError = $"flag 0x{response[7]:X2} instead of OK (0x{FlagOk:X2})";
            return false;
        }

        /// <summary>
        /// Changes the setting value of a single ICU.
        /// </summary>
        public bool SetSpeed(int icuId, int rpm)
        {
            return SetSpeed(icuId, icuId, rpm);
        }

        /// <summary>
        /// Sets the target differential pressure, in mmAq, clamped to -0.5..12.
        /// Only supported by the differential pressure interlock model of the LV32.
        /// </summary>
        public bool SetDifferentialPressure(double mmAq)
        {
            int raw = (int)Math.Round(Math.Clamp(mmAq, -0.5, 12.0) * 100) + 50;

            // STX + MODE1 + LV32_ID + CHECK SUM + ETX
            byte[]? response = Transaction(
                BuildFrame(DifferentialPressureSet, Address(Lv32Id), (byte)(raw >> 8), (byte)raw), 5,
                DifferentialPressureSet);

            return response != null;
        }

        /// <summary>
        /// Reads the measured differential pressure, in mmAq.
        /// Only supported by the differential pressure interlock model of the LV32.
        /// </summary>
        /// <returns>The pressure in mmAq, or null when the transaction failed.</returns>
        public double? GetDifferentialPressure()
        {
            // STX + MODE1 + LV32_ID + DATA0 + DATA1 + CHECK SUM + ETX
            byte[]? response = Transaction(BuildFrame(DifferentialPressureRead, Address(Lv32Id)), 7,
                DifferentialPressureRead);
            if (response == null) return null;

            return (((response[3] << 8) | response[4]) - 50) / 100.0;
        }
        #endregion

        #region Privates
        /// <summary>
        /// Sends a request and returns the validated response. The RS485 line is half duplex
        /// and shared by every command, so one transaction runs at a time.
        /// </summary>
        /// <param name="header">Bytes the response must carry right after the STX (MODE1, MODE2).</param>
        private byte[]? Transaction(byte[] request, int responseLength, params byte[] header)
        {
            SerialPort? port = _serialPort;
            if (port == null || port.IsOpen == false)
            {
                LastError = $"{_comPort} is not open";
                return null;
            }

            lock (_transactionLock)
            {
                List<byte> received = new List<byte>(responseLength * 2);

                try
                {
                    port.DiscardInBuffer();
                    port.Write(request, 0, request.Length);

                    byte[] chunk = new byte[256];

                    Stopwatch stopwatch = Stopwatch.StartNew();
                    while (stopwatch.ElapsedMilliseconds <= ResponseTimeout)
                    {
                        int count = port.BytesToRead;
                        if (count <= 0)
                        {
                            Thread.Sleep(2);
                            continue;
                        }

                        int read = port.Read(chunk, 0, Math.Min(count, chunk.Length));
                        for (int i = 0; i < read; i++) received.Add(chunk[i]);

                        byte[]? response = FindResponse(received, request, responseLength, header);
                        if (response != null)
                        {
                            LastError = string.Empty;
                            return response;
                        }
                    }

                    LastError = received.Count == 0
                        ? $"no reply (0 byte), TX: {ToHex(request)}"
                        : $"no valid {responseLength} byte reply, TX: {ToHex(request)} RX({received.Count}): {ToHex(received)}";
                }
                catch (Exception ex)
                {
                    LastError = $"{ex.Message}, TX: {ToHex(request)} RX({received.Count}): {ToHex(received)}";
                }

                _log.Warn($"{Name} {LastError}");
                return null;
            }
        }

        /// <summary>
        /// Looks for the reply anywhere in what was received, instead of trusting the first bytes:
        /// <br/>- 2 wire RS485 converters without echo cancellation loop the request back first.
        /// <br/>- The line turn-around may put a noise byte in front of the STX.
        /// <br/>The frame cannot be delimited by the ETX, because a PV or SV data byte may
        /// legitimately hold 0x03 (30 rpm), so each STX is tried with the expected length.
        /// </summary>
        private static byte[]? FindResponse(List<byte> received, byte[] request, int length, byte[] header)
        {
            for (int start = 0; start + length <= received.Count; start++)
            {
                if (received[start] != Stx) continue;

                byte[] frame = received.GetRange(start, length).ToArray();
                if (IsFrameValid(frame) == false) continue;

                // A frame identical to the request is the converter echo (SetSpeed replies with
                // the same length and header), not the LV32 reply.
                if (frame.AsSpan().SequenceEqual(request)) continue;

                if (frame.AsSpan(1, header.Length).SequenceEqual(header)) return frame;
            }

            return null;
        }

        private static string ToHex(IEnumerable<byte> data) => string.Join(" ", data.Select(b => b.ToString("X2")));

        /// <summary>
        /// Unpacks the (ID, PV, ALARM, SV) blocks of a PV / ALARM / SV response.
        /// </summary>
        private static IReadOnlyList<IcuStatus> ParseStatus(byte[] response, int icuCount)
        {
            var status = new List<IcuStatus>(icuCount);

            for (int i = 0; i < icuCount; i++)
            {
                int offset = 5 + (i * 4);

                status.Add(new IcuStatus
                {
                    Id = response[offset] & 0x7F,
                    Rpm = response[offset + 1] * 10,
                    Alarm = response[offset + 2],
                    SettingRpm = response[offset + 3] * 10,
                });
            }

            return status;
        }

        /// <summary>
        /// Wraps a payload into STX + payload + CHECK SUM + ETX. The check sum is the low byte
        /// of the sum of every byte between the STX and the ETX.
        /// </summary>
        private static byte[] BuildFrame(params byte[] payload)
        {
            byte[] frame = new byte[payload.Length + 3];

            frame[0] = Stx;
            Array.Copy(payload, 0, frame, 1, payload.Length);

            int sum = 0;
            foreach (byte value in payload) sum += value;

            frame[^2] = (byte)sum;
            frame[^1] = Etx;

            return frame;
        }

        private static bool IsFrameValid(byte[] frame)
        {
            if (frame.Length < 4 || frame[0] != Stx || frame[^1] != Etx) return false;

            int sum = 0;
            for (int i = 1; i < frame.Length - 2; i++) sum += frame[i];

            return (byte)sum == frame[^2];
        }

        private static bool IsRangeValid(int startIcuId, int endIcuId)
        {
            return startIcuId >= 1 && endIcuId <= 32 && startIcuId <= endIcuId;
        }

        /// <summary>Converts an rpm value into the SV byte, rounded to the nearest 10 rpm.</summary>
        private static byte ToSettingValue(int rpm) => (byte)((Math.Clamp(rpm, 0, MaxRpm) + 5) / 10);

        /// <summary>Addresses travel on the wire OR'ed with 0x80.</summary>
        private static byte Address(int id) => (byte)(id | 0x80);

        private readonly string _comPort;
        private readonly ILog _log;
        private readonly object _transactionLock = new object();
        private SerialPort? _serialPort;

        /// <summary>Fixed by the host protocol, not configurable.</summary>
        private const int BaudRate = 9600;
        private const int DataBits = 8;

        private const byte Stx = 0x02;
        private const byte Etx = 0x03;
        private const byte BlockRead = 0x8A;
        private const byte PvAlarmSv = 0x87;
        private const byte UnitCommand = 0x89;
        private const byte CommandRpm = 0x84;
        private const byte DifferentialPressureSet = 0xA1;
        private const byte DifferentialPressureRead = 0xA2;
        private const byte DpuId = 0x9F;
        private const byte FlagOk = 0xB9;
        #endregion
    }
}
