using EQX.Core.Communication.MCProtocol;
using EQX.Motion.Robot;

namespace EQX.Motion.Robot
{
    public class RobotInovanceMC : IDisposable
    {
        #region Private Fields
        private readonly MCProtocolServer _mc;
        protected readonly int _startBit;
        protected readonly int _startWord;
        protected readonly int _inputWordBase;
        protected readonly int _outputWordBase;
        #endregion

        #region Contructors
        public RobotInovanceMC(int id,
            string name,
            string ipAddress,
            int port,
            int startBit = 512,
            int startWord = 32,
            int inputWordBase = 1000,
            int outputWordBase = 2000)
        {
            _mc = new MCProtocolServer(ipAddress, port);
            _startBit = startBit;
            _startWord = startWord;
            _inputWordBase = inputWordBase;
            _outputWordBase = outputWordBase;
        }
        #endregion

        public string IpAddress => _mc.IpAddress;
        public int Port => _mc.Port;
        public virtual bool IsListening => _mc.IsListening;
        public virtual bool IsClientConnected => _mc.IsClientConnected;
        public event EventHandler<string>? ClientConnected
        {
            add => _mc.ClientConnected += value;
            remove => _mc.ClientConnected -= value;
        }

        public event EventHandler<string>? ClientDisconnected
        {
            add => _mc.ClientDisconnected += value;
            remove => _mc.ClientDisconnected -= value;
        }

        public event EventHandler<string>? RequestHandled
        {
            add => _mc.RequestHandled += value;
            remove => _mc.RequestHandled -= value;
        }

        public virtual McResult Start() => _mc.Start();

        public virtual void Stop() => _mc.Stop();

        public void Dispose() => _mc.Dispose();

        // ---- A single bit within a word (e.g. D1000.3) ----

        public virtual McResult<bool> GetWordBit(string address, int bitIndex) => _mc.GetWordBit(address, bitIndex);

        public virtual McResult SetWordBit(string address, int bitIndex, bool value) => _mc.SetWordBit(address, bitIndex, value);

        // ---- Bit devices (M, X, Y, B, L, F, V, ...) ----

        public virtual McResult SetBit(int address, bool value)
        {
            if (!MapBit(address, _inputWordBase, out var wordIndex, out var bitIndex, out var error))
                return McResult.Fail(error);

            return SetWordBit($"D{wordIndex}", bitIndex, value);
        }

        public virtual bool GetBit(int address)
        {
            if (!MapBit(address, _inputWordBase, out var wordIndex, out var bitIndex, out _))
                return false;

            return GetWordBit($"D{wordIndex}", bitIndex).Content;
        }

        /// <summary>
        /// Reads a bit from the robot's response block (Robot-&gt;PC, e.g. D2000), such as ready/done
        /// status bits the robot writes back. Use this instead of <see cref="GetBit"/> for anything
        /// the robot reports rather than a command the PC sends.
        /// </summary>
        public virtual bool GetResponseBit(int address)
        {
            if (!MapBit(address, _outputWordBase, out var wordIndex, out var bitIndex, out _))
                return false;

            return GetWordBit($"D{wordIndex}", bitIndex).Content;
        }

        /// <summary>Reads a robot-to-PC bit and reports missing or disconnected response data.</summary>
        public virtual McResult<bool> ReadResponseBit(int address)
        {
            if (!MapBit(address, _outputWordBase, out var wordIndex, out var bitIndex, out var error))
                return McResult<bool>.Fail(error);

            var register = $"D{wordIndex}";
            if (!_mc.IsClientConnected || !_mc.HasReceivedWords(register, 1))
                return McResult<bool>.Fail($"Robot has not written OUT[{address}] ({register}.{bitIndex})");

            return GetWordBit(register, bitIndex);
        }

        /// <summary>
        /// Maps a logical bit to D-word.bit within the given register block (wordBase).
        /// Address >= StartBit (default 512 / 0x200) is absolute robot numbering.
        /// Address below StartBit is treated as an offset from D0.0 (0 = D0.0, 1 = D0.1).
        /// </summary>
        protected bool MapBit(int address, int wordBase, out int wordIndex, out int bitIndex, out string error)
        {
            wordIndex = 0;
            bitIndex = 0;
            error = string.Empty;

            if (address < 0)
            {
                error = $"Bit address must be >= 0 (StartBit={_startBit}/0x{_startBit:X})";
                return false;
            }

            int offset = address - _startBit;
            wordIndex = wordBase + offset / 16;
            bitIndex = offset % 16;
            return true;
        }

        public virtual McResult SetWord(int address, ushort value) => _mc.SetUInt16($"D{_inputWordBase + address - _startWord}", value);

        public virtual ushort GetWord(int address)
        {
            var result = _mc.GetUInt16($"D{_inputWordBase + address - _startWord}", 1);

            if (result.IsSuccess && result.Content != null && result.Content.Length > 0)
            {
                return result.Content[0];
            }

            return 0;
        }

        /// <summary>Reads a robot-to-PC output word (OUTW), preserving communication errors.</summary>
        public virtual McResult<ushort> GetResponseWord(int address)
        {
            var register = $"D{_outputWordBase + address - _startWord}";
            if (!_mc.IsClientConnected || !_mc.HasReceivedWords(register, 1))
                return McResult<ushort>.Fail($"Robot has not written OUTW[{address}] ({register})");

            var result = _mc.GetUInt16(register, 1);
            if (!result.IsSuccess)
                return McResult<ushort>.Fail(result.Message, result.ErrorCode);

            return result.Content is { Length: > 0 }
                ? McResult<ushort>.Ok(result.Content[0])
                : McResult<ushort>.Fail($"No response word at OUTW[{address}]");
        }

        /// <summary>Reads consecutive float values from the robot-to-PC OUTW block.</summary>
        public virtual McResult<float[]> GetResponseFloats(int startAddress, ushort count)
        {
            var address = $"D{_outputWordBase + startAddress - _startWord}";
            return _mc.HasReceivedWords(address, checked((ushort)(count * 2)))
                ? _mc.GetFloat(address, count)
                : McResult<float[]>.Fail($"No current position received at OUTW[{startAddress}]");
        }
    }
}
