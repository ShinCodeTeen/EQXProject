using System.Collections.Concurrent;
using EQX.Core.Communication.MCProtocol;
using log4net.Util;

namespace EQX.Motion.Robot
{
    /// <summary>
    /// Simulation of <see cref="RobotInovanceMC"/>. No MC server is opened; every write does nothing and returns Ok.
    /// </summary>
    public class RobotInovanceMCSimulation : RobotInovanceMC
    {
        #region Private Fields
        private bool _isListening;
        private ushort _currentFrame = 5;
        private readonly ConcurrentDictionary<int, bool> _requestBits = new();

        private static readonly HashSet<int> FaultStatusBits = new() { 516, 517, 1520 };
        #endregion

        #region Contructors
        public RobotInovanceMCSimulation(int id,
            string name,
            string ipAddress = "127.0.0.1",
            int port = 6000,
            int startBit = 512,
            int startWord = 32,
            int inputWordBase = 1000,
            int outputWordBase = 2000)
            : base(id, name, ipAddress, port, startBit, startWord, inputWordBase, outputWordBase)
        {
        }
        #endregion

        public override bool IsListening => _isListening;
        public override bool IsClientConnected => false;

        public override McResult Start()
        {
            _isListening = true;
            return McResult.Ok();
        }

        public override void Stop()
        {
            _isListening = false;
        }

        public override McResult<bool> GetWordBit(string address, int bitIndex) => McResult<bool>.Ok(false);

        public override McResult SetWordBit(string address, int bitIndex, bool value) => McResult.Ok();

        public override McResult SetBit(int address, bool value)
        {
            _requestBits[address] = value;
            return McResult.Ok();
        }

        public override McResult SetWord(int address, ushort value)
        {
            if (address == 98 && value is 1 or 5)
                _currentFrame = value;
            return McResult.Ok();
        }

        public override ushort GetWord(int address) => 0;
        public override McResult<ushort> GetResponseWord(int address) =>
            McResult<ushort>.Ok(address == 98 ? _currentFrame : (ushort)0);
        public override McResult<float[]> GetResponseFloats(int startAddress, ushort count) =>
            McResult<float[]>.Fail("Simulation has no current robot position");
        public override bool GetResponseBit(int address)
        {
            if (FaultStatusBits.Contains(address)) return false;
            return _requestBits.TryGetValue(address, out bool value) ? value : true;
        }
        public override McResult<bool> ReadResponseBit(int address) => McResult<bool>.Ok(false);
    }
}
