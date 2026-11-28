using EQX.Core.Motion;
using WMX3ApiCLR;

namespace EQX.Motion.ByVendor.WMX
{
    public class MotionWmx : MotionBase
    {
        internal MotionMasterWmx MotionMaster { get; init; } = null!;
        public MotionWmxParameter WMXParameter { get; set; } = null!;


        public override bool IsConnected => MotionMaster?.IsConnected == true;

        public MotionWmx(int id, string name, IMotionParameter parameter)
            : base(id, name, parameter)
        {
            WMXParameter = ((MotionWmxParameter)Parameter);
        }

        protected override bool ActualSearchOrigin()
        {
            if (IsConnected == false) return false;
            return MotionMaster.Motion.StartHome(Id) == CoreMotionErrorCode.None;
        }

        protected override bool ActualInitialization()
        {
            if (IsConnected == false || WMXParameter.Validate(Id).Count > 0) return false;

            if (MotionMaster.Motion.SetGearRatio(
                    Id, WMXParameter.GearRatioNumerator, (WMXParameter.GearRatioDenominator))
                != CoreMotionErrorCode.None)
                return false;

            if (MotionMaster.Motion.SetAxisPolarity(Id, WMXParameter.AxisPolarity)
                != CoreMotionErrorCode.None)
                return false;

            if (MotionMaster.Motion.SetAxisCommandMode(Id, AxisCommandMode.Position)
                != CoreMotionErrorCode.None)
                return false;

            Config.HomeParam home = new Config.HomeParam();
            if (MotionMaster.Motion.GetHomeParam(Id, ref home) != CoreMotionErrorCode.None)
                return false;

            home.HomeType = WMXParameter.HomeType;
            home.HomeDirection = WMXParameter.HomeDirection;

            home.HomingVelocityFast = UserUnitToPulse(WMXParameter.HomingVelocityFast);
            home.HomingVelocityFastAcc = ResolveAcceleration(
                UserUnitToPulse(WMXParameter.HomingVelocityFast), WMXParameter.HomingVelocityFastAcc);
            home.HomingVelocityFastDec = ResolveAcceleration(
                UserUnitToPulse(WMXParameter.HomingVelocityFast), WMXParameter.HomingVelocityFastDec);

            home.HomingVelocitySlow = UserUnitToPulse(WMXParameter.HomingVelocitySlow);
            home.HomingVelocitySlowAcc = ResolveAcceleration(
                UserUnitToPulse(WMXParameter.HomingVelocitySlow), WMXParameter.HomingVelocitySlowAcc);
            home.HomingVelocitySlowDec = ResolveAcceleration(
                UserUnitToPulse(WMXParameter.HomingVelocitySlow), WMXParameter.HomingVelocitySlowDec);

            if (WMXParameter.HomeShiftDistance != 0)
            {
                home.HomeShiftDistance = UserUnitToPulse(WMXParameter.HomeShiftDistance);
                home.HomeShiftVelocity = UserUnitToPulse(WMXParameter.HomeShiftVelocity);
                home.HomeShiftAcc = ResolveAcceleration(
                    UserUnitToPulse(WMXParameter.HomeShiftVelocity), WMXParameter.HomeShiftAcc);
                home.HomeShiftDec = ResolveAcceleration(
                    UserUnitToPulse(WMXParameter.HomeShiftVelocity), WMXParameter.HomeShiftDec);
            }

            home.HomePosition = UserUnitToPulse(WMXParameter.HomePosition);

            if (MotionMaster.Motion.SetHomeParam(Id, home) != CoreMotionErrorCode.None)
                return false;

            Config.LimitParam limit = new Config.LimitParam();
            if (MotionMaster.Motion.GetLimitParam(Id, ref limit) != CoreMotionErrorCode.None)
                return false;

            limit.LSType = WMXParameter.LSType;
            limit.InvertPositiveLSPolarity = WMXParameter.InvertPositiveLSPolarity;
            limit.InvertNegativeLSPolarity = WMXParameter.InvertNegativeLSPolarity;
            limit.LSDec = WMXParameter.LSDec;

            bool iserror = MotionMaster.Motion.SetLimitParam(Id, limit) == CoreMotionErrorCode.None;
            string wmxXmlPath = @"D:\AZS_Stacking\Config\wmx_parameters.xml";
            iserror = MotionMaster.Motion.GetAndExportAll(wmxXmlPath) == CoreMotionErrorCode.None;
            return iserror;
        }

        protected override bool ActualMotionOn()
        {
            if (IsConnected == false) return false;
            const uint servoTimeoutMs = 3000;
            return MotionMaster.Motion.SetServoOn(Id, 1, servoTimeoutMs) == CoreMotionErrorCode.None;
        }

        protected override bool ActualMotionOff()
        {
            if (IsConnected == false) return false;
            const uint servoTimeoutMs = 3000;
            return MotionMaster.Motion.SetServoOn(Id, 0, servoTimeoutMs) == CoreMotionErrorCode.None;
        }

        protected override void UpdateAxisStatus()
        {
            ((MotionStatus)Status).IsConnected = IsConnected;
            if (((MotionStatus)Status).IsConnected == false) return;
            if (MotionMaster.GetAxisStatus(Id, out CoreMotionAxisStatus axis) == false) return;

            ((MotionStatus)Status).IsMotionOn = axis.ServoOn;
            ((MotionStatus)Status).IsHomeDone = axis.HomeDone;
            ((MotionStatus)Status).IsAlarm = axis.AmpAlarm;

            if (axis.OpState == OperationState.Idle)
            {
                ((MotionStatus)Status).IsMotioning = false;
            }
            else if (axis.OpState is OperationState.ECAM or OperationState.Sync or OperationState.SyncCatchUp)
            {
                double actualVel = Math.Abs(PulseToUserUnit(axis.ActualVelocity));
                double cmdVel = Math.Abs(PulseToUserUnit(axis.VelocityCmd));
                ((MotionStatus)Status).IsMotioning = cmdVel > 0.01 || actualVel > 0.05;
            }
            else
            {
                ((MotionStatus)Status).IsMotioning = true;
            }

            ((MotionStatus)Status).HwPosLimitDetect = axis.PositiveLS;
            ((MotionStatus)Status).HwNegLimitDetect = axis.NegativeLS;
            ((MotionStatus)Status).HwHomeSensorDetect = axis.HomeSwitch;
            ((MotionStatus)Status).CommandPosition = PulseToUserUnit(axis.PosCmd);
            ((MotionStatus)Status).ActualPosition = PulseToUserUnit(axis.ActualPos);
            ((MotionStatus)Status).ActualVelocity = PulseToUserUnit(axis.ActualVelocity);
            ((MotionStatus)Status).PositionError = PulseToUserUnit(axis.FollowingError);
        }

        protected override bool ActualMoveAbs(double position, double speed)
        {
            if (IsConnected == false) return false;
            WMX3ApiCLR.Motion.PosCommand command = new WMX3ApiCLR.Motion.PosCommand
            {
                Axis = Id,
                Target = UserUnitToPulse(position)
            };
            if (ConfigureProfile(command.Profile, UserUnitToPulse(speed), false) == false) return false;
            return MotionMaster.Motion.StartPos(command) == CoreMotionErrorCode.None;
        }

        protected override bool ActualMoveInc(double position, double speed)
        {
            if (IsConnected == false) return false;
            WMX3ApiCLR.Motion.PosCommand command = new WMX3ApiCLR.Motion.PosCommand
            {
                Axis = Id,
                Target = UserUnitToPulse(position)
            };
            if (ConfigureProfile(command.Profile, UserUnitToPulse(speed), false) == false) return false;
            return MotionMaster.Motion.StartMov(command) == CoreMotionErrorCode.None;
        }

        protected override void ActualMoveJog(double speed, bool isForward)
        {
            if (IsConnected == false) return;
            WMX3ApiCLR.Motion.JogCommand command = new WMX3ApiCLR.Motion.JogCommand
            {
                Axis = Id
            };
            if (ConfigureProfile(command.Profile, UserUnitToPulse(speed), true) == false) return;
            command.Profile.Velocity *= isForward ? 1 : -1;
            MotionMaster.Motion.StartJog(command);
        }

        public override bool Stop(bool forceStop = true)
        {
            if (IsConnected == false) return false;
            return forceStop
                ? MotionMaster.Motion.ExecQuickStop(Id) == CoreMotionErrorCode.None
                : MotionMaster.Motion.Stop(Id) == CoreMotionErrorCode.None;
        }

        public override bool AlarmReset()
        {
            if (IsConnected == false) return false;
            return MotionMaster.Motion.ClearAmpAlarm(Id) == CoreMotionErrorCode.None;
        }

        public override bool ClearPosition()
        {
            if (IsConnected == false) return false;
            try
            {
                int err1 = MotionMaster.Motion.Home.SetCommandPos(Id, 0);
                int err2 = MotionMaster.Motion.Home.SetFeedbackPos(Id, 0);
                return err1 == 0 && err2 == 0;
            }
            catch
            {
                return false;
            }
        }

        public override bool IsOnPosition(double dPosition)
        {
            double tol = Math.Max(allowPositionDiff, 0.05);
            return Math.Abs(Status.ActualPosition - dPosition) <= tol && !Status.IsMotioning;
        }

        public bool SetPosition(double position)
        {
            if (IsConnected == false) return false;
            try
            {
                int err1 = MotionMaster.Motion.Home.SetCommandPos(Id, position);
                int err2 = MotionMaster.Motion.Home.SetFeedbackPos(Id, position);
                return err1 == 0 && err2 == 0;
            }
            catch
            {
                return false;
            }
        }

        private bool ConfigureProfile(Profile profile, double speed, bool isJog)
        {
            double absoluteSpeed = Math.Abs(speed);

            double acceleration = isJog ? WMXParameter.JogAcceleration : WMXParameter.Acceleration;
            double deceleration = isJog ? WMXParameter.JogDeceleration : WMXParameter.Deceleration;
            if (acceleration <= 0 || deceleration <= 0) return false;

            profile.Type = WMXParameter.ProfileType;
            profile.Velocity = absoluteSpeed;
            profile.Acc = ResolveAcceleration(absoluteSpeed, acceleration);
            profile.Dec = ResolveAcceleration(absoluteSpeed, deceleration);
            return profile.Acc > 0 && profile.Dec > 0;
        }

        private double ResolveAcceleration(double velocity, double accelerationOrSeconds)
        {
            return WMXParameter.AccelUnit == 1
                ? Math.Abs(velocity) / accelerationOrSeconds
                : accelerationOrSeconds;
        }

        private double PulseToUserUnit(double pulse)
        {
            return pulse * WMXParameter.Unit / WMXParameter.Pulse/WMXParameter.ReduceGearRatio;
        }
        private double UserUnitToPulse(double userUnit)
        {
            return userUnit / WMXParameter.Unit * WMXParameter.Pulse * WMXParameter.ReduceGearRatio;
        }
    }
}
