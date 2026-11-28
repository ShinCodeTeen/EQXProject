using SuperSimpleTcp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Core.Communication.MCProtocol
{
    public class MCProtocolServer
    {
        private const int StoreSize = 65536; // addressable points per device code (word or bit)
        private const ushort CompletionOk = 0x0000;
        private const ushort CompletionUnsupportedCommand = 0xC059;
        private const ushort CompletionOutOfRange = 0xC056;

        public string IpAddress { get; }
        public int Port { get; }

        public event EventHandler<string>? ClientConnected;
        public event EventHandler<string>? ClientDisconnected;
        public event EventHandler<string>? RequestHandled;

        private SimpleTcpServer? _tcpServer;

        private readonly object _clientBuffersLock = new();
        private readonly Dictionary<string, List<byte>> _clientBuffers = new();
        private readonly HashSet<string> _connectedClients = new();

        private readonly object _storeLock = new();
        private readonly Dictionary<byte, short[]> _wordStore = new();
        private readonly Dictionary<byte, bool[]> _writtenWords = new();
        private readonly Dictionary<byte, bool[]> _bitStore = new();

        public MCProtocolServer(string ipAddress, int port)
        {
            IpAddress = ipAddress;
            Port = port;
        }

        public bool IsListening => _tcpServer?.IsListening == true;
        public bool IsClientConnected
        {
            get { lock (_clientBuffersLock) return _connectedClients.Count != 0; }
        }

        public McResult Start()
        {
            Stop();
            try
            {
                _tcpServer = new SimpleTcpServer(IpAddress, Port);
                _tcpServer.Events.ClientConnected += OnClientConnected;
                _tcpServer.Events.ClientDisconnected += OnClientDisconnected;
                _tcpServer.Events.DataReceived += OnDataReceived;
                _tcpServer.Start();
                return McResult.Ok();
            }
            catch (Exception ex)
            {
                DisposeTcpServer();
                return McResult.Fail($"Failed to start server: {ex.Message}");
            }
        }

        public void Stop()
        {
            DisposeTcpServer();
            lock (_clientBuffersLock)
            {
                _clientBuffers.Clear();
                _connectedClients.Clear();
            }
            lock (_storeLock) _writtenWords.Clear();
        }

        private void DisposeTcpServer()
        {
            var server = _tcpServer;
            _tcpServer = null;
            if (server is null)
                return;

            try
            {
                if (server.Events is not null)
                {
                    server.Events.ClientConnected -= OnClientConnected;
                    server.Events.ClientDisconnected -= OnClientDisconnected;
                    server.Events.DataReceived -= OnDataReceived;
                }
            }
            catch
            {
            }

            try
            {
                if (server.IsListening)
                    server.Stop();
            }
            catch
            {
            }

            try { server.Dispose(); } catch { }
        }

        public void Dispose() => Stop();

        // ---- Virtual register store: word devices (D, W, R, ZR, TN, CN, ...) ----

        public McResult<short[]> GetInt16(string address, ushort count)
        {
            var raw = GetWords(address, count);
            if (!raw.IsSuccess) return McResult<short[]>.Fail(raw.Message, raw.ErrorCode);
            return McResult<short[]>.Ok(raw.Content!);
        }

        public McResult SetInt16(string address, params short[] values) => SetWords(address, values);

        public McResult<ushort[]> GetUInt16(string address, ushort count)
        {
            var raw = GetWords(address, count);
            if (!raw.IsSuccess) return McResult<ushort[]>.Fail(raw.Message, raw.ErrorCode);
            var result = new ushort[raw.Content!.Length];
            for (int i = 0; i < result.Length; i++) result[i] = unchecked((ushort)raw.Content[i]);
            return McResult<ushort[]>.Ok(result);
        }

        public McResult SetUInt16(string address, params ushort[] values) =>
            SetWords(address, Array.ConvertAll(values, v => unchecked((short)v)));

        public McResult<int[]> GetInt32(string address, ushort count)
        {
            var raw = GetWords(address, (ushort)(count * 2));
            if (!raw.IsSuccess) return McResult<int[]>.Fail(raw.Message, raw.ErrorCode);
            var bytes = new byte[raw.Content!.Length * 2];
            for (int i = 0; i < raw.Content.Length; i++)
                BitConverter.GetBytes(raw.Content[i]).CopyTo(bytes, i * 2);
            var result = new int[count];
            for (int i = 0; i < count; i++) result[i] = BitConverter.ToInt32(bytes, i * 4);
            return McResult<int[]>.Ok(result);
        }

        public McResult SetInt32(string address, params int[] values)
        {
            var words = new short[values.Length * 2];
            for (int i = 0; i < values.Length; i++)
            {
                var bytes = BitConverter.GetBytes(values[i]);
                words[i * 2] = BitConverter.ToInt16(bytes, 0);
                words[i * 2 + 1] = BitConverter.ToInt16(bytes, 2);
            }
            return SetWords(address, words);
        }

        public McResult<float[]> GetFloat(string address, ushort count)
        {
            var raw = GetWords(address, (ushort)(count * 2));
            if (!raw.IsSuccess) return McResult<float[]>.Fail(raw.Message, raw.ErrorCode);
            var bytes = new byte[raw.Content!.Length * 2];
            for (int i = 0; i < raw.Content.Length; i++)
                BitConverter.GetBytes(raw.Content[i]).CopyTo(bytes, i * 2);
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = BitConverter.ToSingle(bytes, i * 4);
            return McResult<float[]>.Ok(result);
        }

        public McResult SetFloat(string address, params float[] values)
        {
            var words = new short[values.Length * 2];
            for (int i = 0; i < values.Length; i++)
            {
                var bytes = BitConverter.GetBytes(values[i]);
                words[i * 2] = BitConverter.ToInt16(bytes, 0);
                words[i * 2 + 1] = BitConverter.ToInt16(bytes, 2);
            }
            return SetWords(address, words);
        }

        /// <summary>True after every word in the range has been written during the current connection.</summary>
        public bool HasReceivedWords(string address, ushort count)
        {
            if (!McDevice.TryParse(address, out var device, out var number) ||
                number < 0 || number + count > StoreSize)
                return false;

            lock (_storeLock)
            {
                if (!_writtenWords.TryGetValue(device.Code, out var written)) return false;
                for (var i = 0; i < count; i++)
                    if (!written[number + i]) return false;
                return true;
            }
        }

        // ---- Virtual register store: a single bit within a word (e.g. D1000.3) ----

        public McResult<bool> GetWordBit(string address, int bitIndex)
        {
            if (bitIndex is < 0 or > 15)
                return McResult<bool>.Fail("Bit index must be between 0 and 15");
            if (!McDevice.TryParse(address, out var device, out var number))
                return McResult<bool>.Fail($"Invalid device address '{address}'");
            if (number < 0 || number >= StoreSize)
                return McResult<bool>.Fail($"Address range out of bounds (max {StoreSize})");

            lock (_storeLock)
            {
                var words = GetOrCreateWordArray(device.Code);
                bool bit = ((words[number] >> bitIndex) & 0x1) != 0;
                return McResult<bool>.Ok(bit);
            }
        }

        public McResult SetWordBit(string address, int bitIndex, bool value)
        {
            if (bitIndex is < 0 or > 15)
                return McResult.Fail("Bit index must be between 0 and 15");
            if (!McDevice.TryParse(address, out var device, out var number))
                return McResult.Fail($"Invalid device address '{address}'");
            if (number < 0 || number >= StoreSize)
                return McResult.Fail($"Address range out of bounds (max {StoreSize})");

            lock (_storeLock)
            {
                var words = GetOrCreateWordArray(device.Code);
                ushort word = unchecked((ushort)words[number]);
                ushort mask = (ushort)(1 << bitIndex);
                word = value ? (ushort)(word | mask) : (ushort)(word & ~mask);
                words[number] = unchecked((short)word);
            }
            return McResult.Ok();
        }

        // ---- Virtual register store: bit devices (M, X, Y, B, L, F, V, ...) ----

        public McResult<bool[]> GetBool(string address, ushort count)
        {
            if (!McDevice.TryParse(address, out var device, out var number))
                return McResult<bool[]>.Fail($"Invalid device address '{address}'");
            if (number < 0 || number + count > StoreSize)
                return McResult<bool[]>.Fail($"Address range out of bounds (max {StoreSize})");

            lock (_storeLock)
            {
                var bits = GetOrCreateBitArray(device.Code);
                var result = new bool[count];
                Array.Copy(bits, number, result, 0, count);
                return McResult<bool[]>.Ok(result);
            }
        }

        public McResult SetBool(string address, params bool[] values)
        {
            if (!McDevice.TryParse(address, out var device, out var number))
                return McResult.Fail($"Invalid device address '{address}'");
            if (number < 0 || number + values.Length > StoreSize)
                return McResult.Fail($"Address range out of bounds (max {StoreSize})");

            lock (_storeLock)
            {
                var bits = GetOrCreateBitArray(device.Code);
                Array.Copy(values, 0, bits, number, values.Length);
            }
            return McResult.Ok();
        }

        private McResult<short[]> GetWords(string address, ushort count)
        {
            if (!McDevice.TryParse(address, out var device, out var number))
                return McResult<short[]>.Fail($"Invalid device address '{address}'");
            if (number < 0 || number + count > StoreSize)
                return McResult<short[]>.Fail($"Address range out of bounds (max {StoreSize})");

            lock (_storeLock)
            {
                var words = GetOrCreateWordArray(device.Code);
                var result = new short[count];
                Array.Copy(words, number, result, 0, count);
                return McResult<short[]>.Ok(result);
            }
        }

        private McResult SetWords(string address, short[] values)
        {
            if (!McDevice.TryParse(address, out var device, out var number))
                return McResult.Fail($"Invalid device address '{address}'");
            if (number < 0 || number + values.Length > StoreSize)
                return McResult.Fail($"Address range out of bounds (max {StoreSize})");

            lock (_storeLock)
            {
                var words = GetOrCreateWordArray(device.Code);
                Array.Copy(values, 0, words, number, values.Length);
                if (!_writtenWords.TryGetValue(device.Code, out var written))
                    _writtenWords[device.Code] = written = new bool[StoreSize];
                Array.Fill(written, true, number, values.Length);
            }
            return McResult.Ok();
        }

        private short[] GetOrCreateWordArray(byte deviceCode)
        {
            if (!_wordStore.TryGetValue(deviceCode, out var arr))
            {
                arr = new short[StoreSize];
                _wordStore[deviceCode] = arr;
            }
            return arr;
        }

        private bool[] GetOrCreateBitArray(byte deviceCode)
        {
            if (!_bitStore.TryGetValue(deviceCode, out var arr))
            {
                arr = new bool[StoreSize];
                _bitStore[deviceCode] = arr;
            }
            return arr;
        }

        // ---- Wire handling ----

        private void OnClientConnected(object? sender, ConnectionEventArgs e)
        {
            lock (_clientBuffersLock) _connectedClients.Add(e.IpPort);
            ClientConnected?.Invoke(this, e.IpPort);
        }

        private void OnClientDisconnected(object? sender, ConnectionEventArgs e)
        {
            lock (_clientBuffersLock)
            {
                _clientBuffers.Remove(e.IpPort);
                _connectedClients.Remove(e.IpPort);
                if (_connectedClients.Count == 0)
                    lock (_storeLock) _writtenWords.Clear();
            }
            ClientDisconnected?.Invoke(this, e.IpPort);
        }

        private void OnDataReceived(object? sender, DataReceivedEventArgs e)
        {
            var frames = new List<byte[]>();
            lock (_clientBuffersLock)
            {
                if (!_clientBuffers.TryGetValue(e.IpPort, out var buffer))
                {
                    buffer = new List<byte>();
                    _clientBuffers[e.IpPort] = buffer;
                }
                buffer.AddRange(e.Data);

                while (TryExtractFrame(buffer, out var frame))
                    frames.Add(frame!);
            }

            foreach (var frame in frames)
                HandleFrame(e.IpPort, frame);
        }

        // Detects 3E (50,00 / 9-byte header) vs 4E (54,00 / 13-byte header) from the subheader and
        // extracts one complete frame once enough bytes have accumulated; leftover/garbage bytes
        // ahead of a recognizable subheader are dropped one at a time to resynchronize.
        private static bool TryExtractFrame(List<byte> buffer, out byte[]? frame)
        {
            frame = null;
            while (buffer.Count >= 2 && !(buffer[0] == 0x50 && buffer[1] == 0x00) && !(buffer[0] == 0x54 && buffer[1] == 0x00))
                buffer.RemoveAt(0);

            if (buffer.Count < 2) return false;

            bool is4E = buffer[0] == 0x54;
            int headerLen = is4E ? 13 : 9;
            if (buffer.Count < headerLen) return false;

            int lengthOffset = is4E ? 11 : 7;
            ushort dataLength = (ushort)(buffer[lengthOffset] | (buffer[lengthOffset + 1] << 8));
            int totalLength = headerLen + dataLength;
            if (buffer.Count < totalLength) return false;

            frame = buffer.GetRange(0, totalLength).ToArray();
            buffer.RemoveRange(0, totalLength);
            return true;
        }

        private void HandleFrame(string ipPort, byte[] frame)
        {
            bool is4E = frame[0] == 0x54;
            int headerLen = is4E ? 13 : 9;
            ushort serialNo = is4E ? BitConverter.ToUInt16(frame, 2) : (ushort)0;

            int accessOffset = is4E ? 6 : 2; // Network No. starts here in both frame types
            byte networkNo = frame[accessOffset];
            byte pcNo = frame[accessOffset + 1];
            ushort moduleIo = BitConverter.ToUInt16(frame, accessOffset + 2);
            byte station = frame[accessOffset + 4];

            int cmdOffset = headerLen + 2; // skip the 2-byte CPU monitoring timer
            ushort command = BitConverter.ToUInt16(frame, cmdOffset);
            ushort subcommand = BitConverter.ToUInt16(frame, cmdOffset + 2);
            int address = frame[cmdOffset + 4] | (frame[cmdOffset + 5] << 8) | (frame[cmdOffset + 6] << 16);
            byte deviceCode = frame[cmdOffset + 7];
            ushort pointCount = BitConverter.ToUInt16(frame, cmdOffset + 8);
            int payloadOffset = cmdOffset + 10;
            bool bitUnit = subcommand == 0x0001;

            ushort completionCode;
            byte[]? responseData = null;
            string summary;

            try
            {
                if (command == 0x0401) // Batch read
                {
                    responseData = ReadStoreForResponse(deviceCode, address, pointCount, bitUnit);
                    completionCode = CompletionOk;
                    summary = $"Batch Read device=0x{deviceCode:X2} addr={address} count={pointCount} ({(bitUnit ? "bit" : "word")}) -> OK";
                }
                else if (command == 0x1401) // Batch write
                {
                    int payloadLength = bitUnit ? (pointCount + 1) / 2 : pointCount * 2;
                    var payload = new byte[payloadLength];
                    Array.Copy(frame, payloadOffset, payload, 0, payloadLength);
                    WriteStoreFromRequest(deviceCode, address, pointCount, bitUnit, payload);
                    completionCode = CompletionOk;
                    summary = $"Batch Write device=0x{deviceCode:X2} addr={address} count={pointCount} ({(bitUnit ? "bit" : "word")}) -> OK";
                }
                else
                {
                    completionCode = CompletionUnsupportedCommand;
                    summary = $"Unsupported command 0x{command:X4} -> rejected (0x{completionCode:X4})";
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                completionCode = CompletionOutOfRange;
                responseData = null;
                summary = $"Command 0x{command:X4} device=0x{deviceCode:X2} addr={address} count={pointCount} -> out of range (0x{completionCode:X4})";
            }

            var response = BuildResponseFrame(is4E, serialNo, networkNo, pcNo, moduleIo, station, completionCode, responseData);
            _tcpServer?.Send(ipPort, response);
            RequestHandled?.Invoke(this, $"{ipPort} | {summary}");
        }

        private byte[] ReadStoreForResponse(byte deviceCode, int address, int pointCount, bool bitUnit)
        {
            lock (_storeLock)
            {
                if (bitUnit)
                {
                    if (address < 0 || address + pointCount > StoreSize) throw new ArgumentOutOfRangeException(nameof(address));
                    var bits = GetOrCreateBitArray(deviceCode);
                    var data = new byte[(pointCount + 1) / 2];
                    for (int i = 0; i < pointCount; i++)
                    {
                        if (!bits[address + i]) continue;
                        data[i / 2] |= (byte)(i % 2 == 0 ? 0x10 : 0x01);
                    }
                    return data;
                }
                else
                {
                    if (address < 0 || address + pointCount > StoreSize) throw new ArgumentOutOfRangeException(nameof(address));
                    var words = GetOrCreateWordArray(deviceCode);
                    var data = new byte[pointCount * 2];
                    for (int i = 0; i < pointCount; i++)
                        BitConverter.GetBytes(words[address + i]).CopyTo(data, i * 2);
                    return data;
                }
            }
        }

        private void WriteStoreFromRequest(byte deviceCode, int address, int pointCount, bool bitUnit, byte[] payload)
        {
            lock (_storeLock)
            {
                if (bitUnit)
                {
                    if (address < 0 || address + pointCount > StoreSize) throw new ArgumentOutOfRangeException(nameof(address));
                    var bits = GetOrCreateBitArray(deviceCode);
                    for (int i = 0; i < pointCount; i++)
                    {
                        byte b = payload[i / 2];
                        bits[address + i] = (i % 2 == 0 ? (b >> 4) & 0x1 : b & 0x1) == 1;
                    }
                }
                else
                {
                    if (address < 0 || address + pointCount > StoreSize) throw new ArgumentOutOfRangeException(nameof(address));
                    var words = GetOrCreateWordArray(deviceCode);
                    if (!_writtenWords.TryGetValue(deviceCode, out var written))
                        _writtenWords[deviceCode] = written = new bool[StoreSize];
                    for (int i = 0; i < pointCount; i++)
                    {
                        words[address + i] = BitConverter.ToInt16(payload, i * 2);
                        written[address + i] = true;
                    }
                }
            }
        }

        private static byte[] BuildResponseFrame(bool is4E, ushort serialNo, byte networkNo, byte pcNo, ushort moduleIo, byte station, ushort completionCode, byte[]? data)
        {
            var frame = new List<byte>();
            if (is4E)
            {
                frame.Add(0xD4); frame.Add(0x00); // 4E response subheader (literal bytes)
                frame.AddRange(BitConverter.GetBytes(serialNo)); // echoed back unchanged
                frame.AddRange(BitConverter.GetBytes((ushort)0)); // fixed/reserved
            }
            else
            {
                frame.Add(0xD0); frame.Add(0x00); // 3E response subheader (literal bytes)
            }

            frame.Add(networkNo);
            frame.Add(pcNo);
            frame.AddRange(BitConverter.GetBytes(moduleIo));
            frame.Add(station);

            var body = new List<byte>();
            body.AddRange(BitConverter.GetBytes(completionCode));
            if (completionCode == CompletionOk && data is not null)
                body.AddRange(data);

            frame.AddRange(BitConverter.GetBytes((ushort)body.Count));
            frame.AddRange(body);
            return frame.ToArray();
        }
    }
}
