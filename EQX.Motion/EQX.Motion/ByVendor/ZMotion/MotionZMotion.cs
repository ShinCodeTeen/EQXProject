using cszmcaux;

namespace EQX.Motion.ByVendor.ZMotion
{
    public class MotionZMotion : MotionBase
    {
        public MotionMasterZMotion MotionMaster { get; init; }

        public override bool IsConnected { get => MotionMaster.IsConnected; protected set => base.IsConnected = value; }

        public MotionZMotion(int id, string name, MotionZMotionParameter parameter) : base(id, name, parameter)
        {
            this.parameter = parameter;
        }

        protected override bool ActualInitialization()
        {
            zmcaux.ZAux_Direct_SetUnits(MotionMaster.CardID, Id, 1);
            return true;
        }

        protected override bool ActualMotionOff()
        {
            zmcaux.ZAux_Direct_SetAxisEnable(MotionMaster.CardID, Id, 0);

            return true;
        }

        protected override bool ActualMotionOn()
        {
            zmcaux.ZAux_Direct_SetAxisEnable(MotionMaster.CardID, Id, 1);

            return true;
        }

        protected override bool ActualMoveInc(double position, double speed)
        {
            zmcaux.ZAux_Direct_SetSpeed(MotionMaster.CardID, Id, MMtoPulse(speed));
            zmcaux.ZAux_Direct_SetAccel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Acceleration) : MMtoPulse(parameter.Acceleration));
            zmcaux.ZAux_Direct_SetDecel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Deceleration) : MMtoPulse(parameter.Deceleration));
            zmcaux.ZAux_Direct_Single_Move(MotionMaster.CardID, Id, MMtoPulse(position));

            return true;
        }

        protected override bool ActualMoveAbs(double position, double speed)
        {
            zmcaux.ZAux_Direct_SetSpeed(MotionMaster.CardID, Id, MMtoPulse(speed));
            zmcaux.ZAux_Direct_SetAccel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Acceleration) : MMtoPulse(parameter.Acceleration));
            zmcaux.ZAux_Direct_SetDecel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Deceleration) : MMtoPulse(parameter.Deceleration));
            zmcaux.ZAux_Direct_Single_MoveAbs(MotionMaster.CardID, Id, MMtoPulse(position));
            return true;
        }

        protected override void ActualMoveJog(double speed, bool isForward)
        {
            zmcaux.ZAux_Direct_SetSpeed(MotionMaster.CardID, Id, MMtoPulse(speed));
            zmcaux.ZAux_Direct_SetAccel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Acceleration) : MMtoPulse(parameter.Acceleration));
            zmcaux.ZAux_Direct_SetDecel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Deceleration) : MMtoPulse(parameter.Deceleration));
            zmcaux.ZAux_Direct_Single_Vmove(MotionMaster.CardID, Id, isForward ? 1 : -1);
        }

        protected override bool ActualSearchOrigin()
        {
            zmcaux.ZAux_Direct_SetSpeed(MotionMaster.CardID, Id, MMtoPulse(parameter.HomeHighVelocity));
            zmcaux.ZAux_Direct_SetCreep(MotionMaster.CardID, Id, MMtoPulse(parameter.HomeLowVelocity));
            zmcaux.ZAux_Direct_SetAccel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(parameter.HomeHighVelocity / parameter.HomeAcceleration) : MMtoPulse(parameter.HomeAcceleration));
            zmcaux.ZAux_Direct_SetDecel(MotionMaster.CardID, Id, parameter.AccelUnit == 1 ? MMtoPulse(parameter.HomeHighVelocity / parameter.HomeAcceleration) : MMtoPulse(parameter.HomeAcceleration));
            zmcaux.ZAux_BusCmd_SetDatumOffpos(MotionMaster.CardID, (uint)Id, MMtoPulse(parameter.HomeOffset));
            zmcaux.ZAux_BusCmd_Datum(MotionMaster.CardID, (uint)Id, (uint)parameter.HomeMethod);
            return true;
        }

        public override bool Stop(bool forceStop = true)
        {
            zmcaux.ZAux_Direct_Single_Cancel(MotionMaster.CardID, Id, 3);
            return true;
        }

        protected override void UpdateAxisStatus()
        {
            float cmdPos = 0;
            zmcaux.ZAux_Direct_GetDpos(MotionMaster.CardID, Id, ref cmdPos);
            ((MotionStatus)Status).CommandPosition = PulseToMM((int)cmdPos);

            float actualPos = 0;
            zmcaux.ZAux_Direct_GetMpos(MotionMaster.CardID, Id, ref actualPos);
            ((MotionStatus)Status).ActualPosition = PulseToMM((int)actualPos);

            int axisStatus = 0;
            zmcaux.ZAux_Direct_GetAxisStatus(MotionMaster.CardID, Id, ref axisStatus);

            ((MotionStatus)Status).HwPosLimitDetect = (axisStatus & (0x01 << 4)) > 0;
            ((MotionStatus)Status).HwNegLimitDetect = (axisStatus & (0x01 << 5)) > 0;
            ((MotionStatus)Status).IsAlarm = (axisStatus & (0x01 << 1)) > 0 ||
                                            (axisStatus & (0x01 << 3)) > 0 ||
                                            (axisStatus & (0x01 << 8)) > 0 ||
                                            (axisStatus & (0x01 << 9)) > 0 ||
                                            (axisStatus & (0x01 << 10)) > 0 ||
                                            (axisStatus & (0x01 << 12)) > 0 ||
                                            (axisStatus & (0x01 << 14)) > 0 ||
                                            (axisStatus & (0x01 << 18)) > 0 ||
                                            (axisStatus & (0x01 << 21)) > 0;

            float velocity = 0;
            zmcaux.ZAux_Direct_GetSpeed(MotionMaster.CardID, Id, ref velocity);
            ((MotionStatus)Status).ActualVelocity = PulseToMM((int)velocity);

            uint homeStatus = 0;
            zmcaux.ZAux_BusCmd_GetHomeStatus(MotionMaster.CardID, (uint)Id, ref homeStatus);
            ((MotionStatus)Status).IsHomeDone = homeStatus == 1;

            int axisEnable = 0;
            zmcaux.ZAux_Direct_GetAxisEnable(MotionMaster.CardID, Id, ref axisEnable);
            ((MotionStatus)Status).IsMotionOn = axisEnable == 1;

            int idleValue = 0;
            zmcaux.ZAux_Direct_GetIfIdle(MotionMaster.CardID, Id, ref idleValue);
            ((MotionStatus)Status).IsMotioning = idleValue == 0;
        }

        public override bool AlarmReset()
        {
            zmcaux.ZAux_BusCmd_DriveClear(MotionMaster.CardID, (uint)Id, 0);
            return base.AlarmReset();
        }

        #region Privates
        private readonly MotionZMotionParameter parameter;
        #endregion
    }
}
