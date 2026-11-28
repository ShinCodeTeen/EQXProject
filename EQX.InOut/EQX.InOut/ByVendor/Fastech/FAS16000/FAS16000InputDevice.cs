using FASTECH;

namespace EQX.InOut
{
    public class FAS16000InputDevice<TEnum> : InputDeviceBase<TEnum> where TEnum : Enum
    {
        private readonly int _boardIndex;

        public FAS16000InputDevice(int boardIndex, IEnumerable<int>? defaultOnInputs = null)
        {
            _boardIndex = boardIndex;
            IsConnected = true;

            if (defaultOnInputs != null)
            {
                foreach (int pin in defaultOnInputs)
                {
                    SimulationInputValue[pin] = true;
                }
            }
        }

        public bool[] SimulationInputValue { get; } = new bool[16];

        protected override bool ActualGetInput(int index)
        {
#if SIMULATION
            return SimulationInputValue[index];
#else
            int ioInput = 0;
            FasFM16000Lib.FAS_GetIo(_boardIndex, true, ref ioInput);

            return (ioInput & (1 << index)) == (1 << index);
#endif
        }
    }
}
