using cszmcaux;
using EQX.Core.InOut;
using EQX.Motion.ByVendor.ZMotion;

namespace EQX.InOut
{
    public class ZMotionInputDevice<TEnum> : InputDeviceBase<TEnum> where TEnum : Enum
    {
        public MotionMasterZMotion MotionMaster { get; init; } = null!;

        /// <summary>Offset cộng vào pin index khi đọc IO trên card (mặc định 0).</summary>
        public int PinOffset { get; init; }

        public override bool IsConnected => MotionMaster?.IsConnected == true;

        public override void InverseStatus(IDInput input)
        {
            if (MotionMaster is null || IsConnected == false) return;

            int invert = 0;
            zmcaux.ZAux_Direct_GetInvertIn(MotionMaster.CardID, input.Id + PinOffset, ref invert);
            zmcaux.ZAux_Direct_SetInvertIn(MotionMaster.CardID, input.Id + PinOffset, invert == 0 ? 1 : 0);
        }

        protected override bool ActualGetInput(int index)
        {
            if (MotionMaster is null || IsConnected == false) return false;

            uint value = 0;
            int ret = zmcaux.ZAux_Direct_GetIn(MotionMaster.CardID, index + PinOffset, ref value);
            return ret == 0 && value != 0;
        }
    }
}
