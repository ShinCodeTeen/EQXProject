namespace EQX.Motion
{
    public class ConveyorSetting
    {
        public double RollerDiameter { get; set; } = 21.0;
        public double GearHeadRatio { get; set; } = 10.0;
        public double SprocketRatio { get; set; } = 1.0;
        public double MaxVelocity { get; set; } = 400.0;
        public int MaxMotorSpeed { get; set; } = 4000;

        public bool IsValid => RollerDiameter > 0 && GearHeadRatio > 0 && SprocketRatio > 0 && MaxVelocity > 0 && MaxMotorSpeed > 0;

        public double MotorSpeedPerBeltVelocity => 60.0 * GearHeadRatio / (Math.PI * RollerDiameter * SprocketRatio);

        public int ToMotorSpeed(double beltVelocity)
        {
            double motorSpeed = Math.Min(beltVelocity, MaxVelocity) * MotorSpeedPerBeltVelocity;
            return (int)Math.Round(Math.Min(motorSpeed, MaxMotorSpeed));
        }

        public int ToMotorAcceleration(int motorSpeed, double rampTime)
        {
            return (int)Math.Round(Math.Min(Math.Abs(motorSpeed) / rampTime, int.MaxValue));
        }

        public double ToBeltVelocity(double motorSpeed) => motorSpeed / MotorSpeedPerBeltVelocity;

        public override string ToString() =>
            $"Roller Ø{RollerDiameter} mm, GearHead 1:{GearHeadRatio}, Sprocket x{SprocketRatio}, Max {MaxVelocity} mm/s, Max Motor {MaxMotorSpeed} r/min";
    }
}
