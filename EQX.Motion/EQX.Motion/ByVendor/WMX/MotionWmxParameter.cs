using WMX3ApiCLR;

namespace EQX.Motion.ByVendor.WMX
{
    public class MotionWmxParameter : MotionParameter
    {
        public int _wmxAxis { get; set; } = -1;

        #region Axis parameter
        public double GearRatioNumerator { get; set; }
        public double GearRatioDenominator { get; set; }
        public sbyte AxisPolarity { get; set; } = 1;
        #endregion

        #region Home parameter
        public Config.HomeType HomeType { get; set; } = Config.HomeType.CurrentPos;
        public Config.HomeDirection HomeDirection { get; set; } = Config.HomeDirection.Positive;
        public double HomingVelocityFast { get; set; }
        public double HomingVelocityFastAcc { get; set; }
        public double HomingVelocityFastDec { get; set; }
        public double HomingVelocitySlow { get; set; }
        public double HomingVelocitySlowAcc { get; set; }
        public double HomingVelocitySlowDec { get; set; }
        public double HomeShiftDistance { get; set; } = 0.0;
        public double HomeShiftVelocity { get; set; }
        public double HomeShiftAcc { get; set; }
        public double HomeShiftDec { get; set; }
        public double HomePosition { get; set; } = 0.0;
        #endregion

        #region Limit parameter
        public Config.LimitSwitchType LSType { get; set; } = Config.LimitSwitchType.None;
        public bool InvertPositiveLSPolarity { get; set; }
        public bool InvertNegativeLSPolarity { get; set; }
        public double LSDec { get; set; }
        #endregion

        #region Profile parameter
        public ProfileType ProfileType { get; set; } = ProfileType.Trapezoidal;

        public uint AccelUnit { get; set; } = 1;

        public double JogAcceleration { get; set; }
        public double JogDeceleration { get; set; }
        public double? MaximumJerk { get; set; }
        #endregion

        public IReadOnlyList<string> Validate(int? expectedAxis = null)
        {
            List<string> errors = new List<string>();

            if (string.IsNullOrWhiteSpace(Name)) errors.Add("Name is required.");
            if (_wmxAxis < 0) errors.Add("_wmxAxis must be zero or greater.");
            if (expectedAxis.HasValue && _wmxAxis != expectedAxis.Value)
                errors.Add($"_wmxAxis ({_wmxAxis}) does not match motion id ({expectedAxis.Value}).");
            if (GearRatioNumerator <= 0 || GearRatioDenominator <= 0)
                errors.Add("Gear ratio numerator and denominator must be greater than zero.");
            if (AxisPolarity is not (-1 or 1))
                errors.Add("AxisPolarity only supports -1 or 1.");
                if (Velocity <= 0 || MaxVelocity <= 0 || Velocity > MaxVelocity)
                errors.Add("0 < Velocity <= MaxVelocity is required.");
            if (Acceleration <= 0 || Deceleration <= 0)
                errors.Add("Acceleration and Deceleration must be greater than zero.");
            if (AccelUnit > 1)
                errors.Add("AccelUnit only supports 0 (unit/s^2) or 1 (seconds).");
            if (JogAcceleration <= 0 || JogDeceleration <= 0)
                errors.Add("JogAcceleration and JogDeceleration must be greater than zero.");
            if (MaximumJerk.HasValue && MaximumJerk.Value <= 0)
                errors.Add("MaximumJerk must be greater than zero when configured.");
            if (HomingVelocityFast <= 0 || HomingVelocitySlow <= 0)
                errors.Add("Home velocities must be greater than zero.");
            if (HomingVelocityFastAcc <= 0 || HomingVelocityFastDec <= 0 ||
                HomingVelocitySlowAcc <= 0 || HomingVelocitySlowDec <= 0 )
                errors.Add("Home acceleration/deceleration values must be greater than zero.");
            if (LSType != Config.LimitSwitchType.None && LSDec <= 0)
                errors.Add("LSDec must be greater than zero when a limit switch is enabled.");

            return errors;
        }
    }
}
