namespace EQX.Device.PLC.Mitsubishi
{
    public class SimulationCCLinkIEBoard : CCLinkIEBoard
    {
        private readonly Dictionary<(int StationNo, int DeviceType), short[]> _memory = new();

        public SimulationCCLinkIEBoard(int id, string name, int stationNo = 1)
            : base(id, name, stationNo)
        {
        }

        protected override int Open(short channel, out int path)
        {
            path = 1;
            return 0;
        }

        protected override int Close(int path)
        {
            return 0;
        }

        protected override int Receive(int path, MelsecAddress address, short[] buffer)
        {
            Memory(address, buffer.Length).AsSpan(WordIndex(address), buffer.Length).CopyTo(buffer);
            return 0;
        }

        protected override int Send(int path, MelsecAddress address, short[] values)
        {
            values.CopyTo(Memory(address, values.Length).AsSpan(WordIndex(address)));
            return 0;
        }

        protected override int SetBit(int path, MelsecAddress address, bool value)
        {
            short[] memory = Memory(address, 1);
            int index = WordIndex(address);
            int mask = 1 << (address.Number % 16);
            memory[index] = (short)(value ? memory[index] | mask : memory[index] & ~mask);
            return 0;
        }

        private static int WordIndex(MelsecAddress address)
        {
            return address.IsBit ? address.Number / 16 : address.Number;
        }

        private short[] Memory(MelsecAddress address, int length)
        {
            var key = (address.StationNo, address.DeviceType);
            int needed = WordIndex(address) + length;

            if (_memory.TryGetValue(key, out short[]? memory) == false || memory.Length < needed)
            {
                Array.Resize(ref memory, needed);
                _memory[key] = memory;
            }

            return memory;
        }
    }
}
