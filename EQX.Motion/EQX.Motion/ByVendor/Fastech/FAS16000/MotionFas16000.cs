using EQX.Core.Motion;
using FASTECH;
using log4net;

namespace EQX.Motion
{
    public class MotionFas16000 : MotionBase
    {
        private static readonly ILog _log = LogManager.GetLogger("Motion");
        private string? _lastAlarmMessage;

        public MotionFas16000(int id, string name, IMotionParameter parameter)
            : base(id, name, parameter)
        {
            Status = new MotionFas16000Status();
        }

        private double GearRatio => 1000.0 * Parameter.Unit / Parameter.Pulse;

        private MotionFas16000Status? FasStatus => Status as MotionFas16000Status;

        #region Connection / servo
        protected override bool ActualConnect()
        {
            bool result = FasFM16000Lib.FAS_Open();
            if (result == false) _log.Error($"{Name} connect error");
            else _log.Debug($"{Name} connect success!");

            IsConnected = result;
            ((MotionStatus)Status).IsConnected = result;
            return result;
        }

        protected override bool ActualDisconnect()
        {
            FasFM16000Lib.FAS_Close();
            IsConnected = false;
            ((MotionStatus)Status).IsConnected = false;
            return true;
        }

        protected override bool ActualInitialization()
        {
            ActualDisconnect();
            bool connected = ActualConnect();
            if (connected) ActualMotionOn();
            return connected;
        }

        protected override bool ActualMotionOn()
        {
            return FasFM16000Lib.FAS_ServoEnable(Id, true) == FasFM16000Lib.FMM_OK;
        }

        protected override bool ActualMotionOff()
        {
            return FasFM16000Lib.FAS_ServoEnable(Id, false) == FasFM16000Lib.FMM_OK;
        }

        public override bool AlarmReset()
        {
            if (Status.IsMotionOn) MotionOff();

            bool ok = FasFM16000Lib.FAS_ServoAlarmReset(Id) == FasFM16000Lib.FMM_OK;

            if (Status.IsMotionOn == false) MotionOn();

            return ok;
        }
        #endregion

        #region Motion
        protected override bool ActualSearchOrigin()
        {
            return FasFM16000Lib.FAS_MoveOriginSingleAxis(Id) == FasFM16000Lib.FMM_OK;
        }

        protected override bool ActualMoveAbs(double position, double velocity)
        {
            return FasFM16000Lib.FAS_MoveSingleAxisAbsPos(Id, (int)(position * 1000 / GearRatio), (uint)(int)(velocity * 1000)) == FasFM16000Lib.FMM_OK;
        }

        protected override bool ActualMoveInc(double position, double velocity)
        {
            return FasFM16000Lib.FAS_MoveSingleAxisIncPos(Id, (int)(position * 1000 / GearRatio), (uint)(int)(velocity * 1000)) == FasFM16000Lib.FMM_OK;
        }

        protected override void ActualMoveJog(double speed, bool isForward)
        {
            FasFM16000Lib.FAS_MoveVelocity(Id, (int)(speed * 1000 / GearRatio), isForward ? 1 : 0);
        }

        public override bool Stop(bool forceStop = false)
        {
            return forceStop
                ? FasFM16000Lib.FAS_EmergencyStop(Id) == FasFM16000Lib.FMM_OK
                : FasFM16000Lib.FAS_MoveStop(Id) == FasFM16000Lib.FMM_OK;
        }

        public override bool ClearPosition()
        {
            FasFM16000Lib.FAS_SetActualPos(Id, 0);
            FasFM16000Lib.FAS_SetCommandPos(Id, 0);
            return true;
        }
        #endregion

        #region Status
        protected override void UpdateAxisStatus()
        {
            MotionFas16000Status? s = FasStatus;
            if (s == null) return;

            int axisStatus = 0;
            double actualPos = 0, commandPos = 0;
            FasFM16000Lib.FAS_GetAxisStatus(Id, ref axisStatus);
            FasFM16000Lib.FAS_GetCommandPos(Id, ref commandPos);
            FasFM16000Lib.FAS_GetActualPos(Id, ref actualPos);

            s.AxisStatus = (uint)axisStatus;
            s.ActualPosition = actualPos / (1000 / GearRatio);
            s.CommandPosition = commandPos / (1000 / GearRatio);

            s.IsHomeDone = (s.AxisStatus & FasFM16000Lib.FFLAG_ZERORETOK) > 0;
            s.IsMotionOn = (s.AxisStatus & FasFM16000Lib.FFLAG_SERVOON) > 0;
            s.IsMotioning = FasFM16000Lib.FAS_IsMotioning(Id);

            s.HwPosLimitDetect = (s.AxisStatus & FasFM16000Lib.FFLAG_HWPOSILMT) > 0;
            s.HwNegLimitDetect = (s.AxisStatus & FasFM16000Lib.FFLAG_HWNEGALMT) > 0;
            s.HwHomeSensorDetect = (s.AxisStatus & FasFM16000Lib.FFLAG_HOMESENSOR) > 0;

            s.IsAlarm = (s.AxisStatus & FasFM16000Lib.FFLAG_ERRORALL) > 0;

            string? message = null;
            if (s.IsHomeDone)
            {
                if ((s.AxisStatus & FasFM16000Lib.FFLAG_HWNEGALMT) > 0) { s.IsAlarm = true; message = $"{Name} Hardware negative limit(-) detected"; }
                if ((s.AxisStatus & FasFM16000Lib.FFLAG_HWPOSILMT) > 0) { s.IsAlarm = true; message = $"{Name} Hardware positive limit(+) detected"; }
                if ((s.AxisStatus & FasFM16000Lib.FFLAG_SWNEGALMT) > 0) { s.IsAlarm = true; message = $"{Name} Software negative limit(-) detected"; }
                if ((s.AxisStatus & FasFM16000Lib.FFLAG_SWPOGILMT) > 0) { s.IsAlarm = true; message = $"{Name} Software positive limit(+) detected"; }
            }

            if (message != null && message != _lastAlarmMessage) _log.Error(message);
            _lastAlarmMessage = message;
        }
        #endregion
    }
}
