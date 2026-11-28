namespace EQX.Motion.ByVendor.ZMotion
{
    public class MotionZMotionParameter : MotionParameter
    {
        public int HomeMethod { get; set; }
        public int Units { get; set; }
        public uint AccelUnit { get; set; }

        public double HomeOffset { get; set; }
        public double HomeAcceleration { get; set; }
        public double HomeLowVelocity { get; set; }
        public double HomeHighVelocity { get; set; }
    }
}
