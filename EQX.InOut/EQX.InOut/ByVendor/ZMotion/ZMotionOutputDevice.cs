using cszmcaux;
using EQX.Motion.ByVendor.ZMotion;

namespace EQX.InOut
{
    public class ZMotionOutputDevice<TEnum> : OutputDeviceBase<TEnum> where TEnum : Enum
    {
        public MotionMasterZMotion MotionMaster { get; init; } = null!;

        /// <summary>Offset cộng vào pin index khi ghi IO trên card (mặc định 0).</summary>
        public int PinOffset { get; init; }

        public override bool IsConnected => MotionMaster?.IsConnected == true;

        protected override bool GetOutput(int index)
        {
            if (MotionMaster is null || IsConnected == false) return false;

            uint value = 0;
            int ret = zmcaux.ZAux_Direct_GetOp(MotionMaster.CardID, index + PinOffset, ref value);
            return ret == 0 && value != 0;
        }

        protected override bool SetOutput(int index, bool value)
        {
            if (MotionMaster is null || IsConnected == false) return false;

            return zmcaux.ZAux_Direct_SetOp(MotionMaster.CardID, index + PinOffset, value ? 1u : 0u) == 0;
        }
    }
}
