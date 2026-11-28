using FASTECH;

namespace EQX.InOut
{
    public class FAS16000OutputDevice<TEnum> : OutputDeviceBase<TEnum> where TEnum : Enum
    {
        private readonly int _boardIndex;

        public FAS16000OutputDevice(int boardIndex)
        {
            _boardIndex = boardIndex;
            IsConnected = true;
        }

        protected override bool GetOutput(int index)
        {
#if SIMULATION
            return base.GetOutput(index);
#else
            int outputStatus = 0;
            FasFM16000Lib.FAS_GetIoOutputStatus(_boardIndex, true, ref outputStatus);

            return (outputStatus & (1 << index)) == (1 << index);
#endif
        }

        protected override bool SetOutput(int index, bool value)
        {
#if SIMULATION
            return base.SetOutput(index, value);
#else
            FasFM16000Lib.FAS_SetIoBit(_boardIndex, true, index, value);
            return true;
#endif
        }
    }
}
