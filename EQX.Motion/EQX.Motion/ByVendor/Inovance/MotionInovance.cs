using Advantech.Motion;
using Inovance.InoMotionCotrollerShop.InoServiceContract.EtherCATConfigApi;
using System.Drawing;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using log4net;

namespace EQX.Motion.ByVendor.Inovance
{
    internal enum EInovanceAxisStatus : uint
    {
        AX_ALARM = 0x01,
        AX_MOTION_ON = 0x02,
        AX_BUSY = 0x04,
        AX_ARRIVED = 0x08,
        AX_POS_LIMIT = 0x10,
        AX_NEG_LIMIT = 0x20,
        AX_SOFT_POS_LIMIT = 0x40,
        AX_SOFT_NEG_LIMIT = 0x80,
        AX_ERRPOS = 0x100,
        AX_EMG_STOP = 0x200,
        AX_ECAT = 0x400,
        AX_SW_ABNOR = 0x800,
        AX_WARNING = 0x1000,
        AX_HOME = 0x2000,
    }

    public static class MotionHelpers
    {
        /// <summary>
        /// 
        /// </summary>
        /// <param name="encoderResolution">Total of resolution</param>
        /// <param name="gearRatio">Reduce gear ratio</param>
        /// <param name="pitch">um</param>
        /// <returns></returns>
        private static double PositionFactor(int encoderResolution, int gearRatio, int pitch)
        {
            return (1.0 * encoderResolution * gearRatio) / (pitch * 1.0);
        }

        public static int MotorResolution(int encoderResolution, int gearRatio, int pitch)
        {
            double positionFactor = PositionFactor(encoderResolution, gearRatio, pitch);
            return (int)(positionFactor * GetMultiplier(positionFactor.ToString()));
        }

        public static int ShaftResolution(int encoderResolution, int gearRatio, int pitch)
        {
            double positionFactor = PositionFactor(encoderResolution, gearRatio, pitch);
            return (int)(GetMultiplier(positionFactor.ToString()));
        }

        static int GetMultiplier(string numStr)
        {
            // Chuẩn hóa: bỏ ký tự '+' hoặc khoảng trắng
            numStr = numStr.Trim().TrimStart('+');

            // Nếu không có dấu phẩy hoặc dấu chấm → là số nguyên
            if (!numStr.Contains('.') && !numStr.Contains(','))
                return 1;

            // Dùng dấu '.' làm chuẩn
            numStr = numStr.Replace(',', '.');

            // Tách phần nguyên và phần thập phân
            string[] parts = numStr.Split('.');
            if (parts.Length < 2)
                return 1;

            string decimalPart = parts[1].TrimEnd('0'); // Bỏ các số 0 vô nghĩa

            if (decimalPart.Length == 0)
                return 1;

            int decimalPlaces = Math.Min(decimalPart.Length, 5);
            int multiplier = (int)Math.Pow(10, decimalPlaces);
            return multiplier;
        }

        public static (uint motor, uint shaft) GetGearRatio(int encoderResolution, double gearRatio, double unit)
        {
            long gearNum = (long)Math.Round(gearRatio * 1000);
            long gearDen = 1000;

            long pitch = (long)Math.Round(unit * 1000);

            if (encoderResolution <= 0 || gearNum <= 0 || pitch <= 0)
                throw new ArgumentException("Encoder resolution / gear ratio / unit invalid");

            long num = (long)encoderResolution * gearNum;
            long den = pitch * gearDen;

            long g = Gcd(num, den);
            num /= g;
            den /= g;

            if (num > uint.MaxValue || den > uint.MaxValue)
                throw new OverflowException($"Gear ratio {num}/{den} invalid Max Value");

            return ((uint)num, (uint)den);
        }

        private static long Gcd(long a, long b)
        {
            while (b != 0) { long t = a % b; a = b; b = t; }
            return Math.Abs(a);
        }
    }

    public class MotionInovance : MotionBase
    {
        public MotionMasterInovance MotionMaster { get; init; }

        public override bool IsConnected => MotionMaster.IsConnected;

        public MotionInovance(int id, string name, MotionInovanceParameter parameter) : base(id, name, parameter)
        {
            this.parameter = parameter;

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) == false)
            {
                throw new Exception("Only Windows OS supported");
            }
        }

        protected override bool ActualInitialization()
        {
            uint abortCode = 0;
            bool bRet = true;

            short nphyStationId = 0, nphySlotId = 0;
            bRet &= ImcApi.IMC_GetAxEcatStation(MotionMaster.ControllerId, (ushort)Id, ref nphyStationId, ref nphySlotId) == ImcApi.EXE_SUCCESS;

            var (motorResolution, shaftResolution) = MotionHelpers.GetGearRatio(parameter.EncoderResolution, parameter.ReduceGearRatio, parameter.Unit);

            bRet &= ImcApi.IMC_SetEcatSdo(MotionMaster.ControllerId, nphyStationId, 0x6091, 0x01, BitConverter.GetBytes(motorResolution), 4, ref abortCode) == ImcApi.EXE_SUCCESS;
            bRet &= ImcApi.IMC_SetEcatSdo(MotionMaster.ControllerId, nphyStationId, 0x6091, 0x02, BitConverter.GetBytes(shaftResolution), 4, ref abortCode) == ImcApi.EXE_SUCCESS;

            if (IsCyclic)
            {
                double cyclePulse = parameter.CycleDistance * parameter.Pulse / parameter.Unit;
                if (cyclePulse < 1 || cyclePulse > int.MaxValue) return false;
            }

            return bRet;
        }
        protected override bool ActualMotionOn()
        {
            return ImcApi.IMC_AxServoOn(MotionMaster.ControllerId, (short)Id) == ImcApi.EXE_SUCCESS;
        }

        protected override bool ActualMotionOff()
        {
            return ImcApi.IMC_AxServoOff(MotionMaster.ControllerId, (short)Id) == ImcApi.EXE_SUCCESS;
        }

        public override bool AlarmReset()
        {
            return ImcApi.IMC_ClrAxSts(MotionMaster.ControllerId, (short)Id) == ImcApi.EXE_SUCCESS;
        }

        protected override void ActualMoveJog(double speed, bool isForward)
        {
            ImcApi.IMC_SetSingleAxMvPara(MotionMaster.ControllerId, (short)Id, MMtoPulse(speed),
                parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Acceleration) : MMtoPulse(parameter.Acceleration),
                parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Deceleration) : MMtoPulse(parameter.Deceleration));
            if (IsCyclic)
            {
                jogStartTick = Environment.TickCount64;
                isCycleMode = false;
            }
            ImcApi.IMC_StartJogMove(MotionMaster.ControllerId, (short)Id, MMtoPulse(speed) * (isForward ? 1 : -1));
        }

        protected override bool ActualMoveAbs(double position, double speed)
        {
            ImcApi.IMC_SetSingleAxMvPara(MotionMaster.ControllerId, (short)Id, MMtoPulse(speed),
                parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Acceleration) : MMtoPulse(parameter.Acceleration),
                parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Deceleration) : MMtoPulse(parameter.Deceleration));

            if (IsCyclic)
            {
                if (IsOnPosition(position)) return true;
                if (EnterCycleMode() == false) return false;

                int prfPos = 0;
                ImcApi.IMC_GetCycleMovePrfPos(MotionMaster.ControllerId, (short)Id, ref prfPos);
                int distance = (WrapPulse(MMtoPulse(position)) - prfPos) % CyclePulse;

                int nearTurn = CyclePulse - CyclePulse / 36;
                if (distance > nearTurn) distance -= CyclePulse;
                else if (distance < -nearTurn) distance += CyclePulse;

                return StartCycleMove(distance);
            }

            return ImcApi.IMC_StartPtpMove(MotionMaster.ControllerId, (short)Id, MMtoPulse(position), 0) == ImcApi.EXE_SUCCESS;
        }

        protected override bool ActualMoveInc(double position, double speed)
        {
            ImcApi.IMC_SetSingleAxMvPara(MotionMaster.ControllerId, (short)Id, MMtoPulse(speed),
                parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Acceleration) : MMtoPulse(parameter.Acceleration),
                parameter.AccelUnit == 1 ? MMtoPulse(speed / parameter.Deceleration) : MMtoPulse(parameter.Deceleration));
            if (IsCyclic)
            {
                if (EnterCycleMode() == false) return false;
                return StartCycleMove(MMtoPulse(position));
            }

            return ImcApi.IMC_StartPtpMove(MotionMaster.ControllerId, (short)Id, MMtoPulse(position), 1) == ImcApi.EXE_SUCCESS;
        }

        public override bool Stop(bool forceStop = true)
        {
            return ImcApi.IMC_AxMoveStop(MotionMaster.ControllerId, (short)Id, (short)(forceStop ? 1 : 0)) == ImcApi.EXE_SUCCESS;
        }

        protected override bool ActualSearchOrigin()
        {
            ImcApi.THomingPara homingPara = new ImcApi.THomingPara();
            homingPara.homeMethod = (short)parameter.HomeMethod;
            homingPara.offset = MMtoPulse(parameter.HomeOffset);

            homingPara.lowVel = (uint)MMtoPulse(parameter.HomeLowVelocity);
            homingPara.highVel = (uint)MMtoPulse(parameter.HomeHighVelocity);
            homingPara.acc = (uint)(parameter.AccelUnit == 1 ? MMtoPulse(parameter.HomeHighVelocity / parameter.HomeAcceleration) : MMtoPulse(parameter.HomeAcceleration));
            homingPara.overtime = 60000;

            homingStartTick = Environment.TickCount64;
            isHomingStarting = true;

            if (IsCyclic)
            {
                lock (cycleLock)
                {
                    isCycleMode = false;
                    hasCycleRef = false;
                    isHomingActive = true;
                    isHomingSeenInProgress = false;
                }
            }

            uint ret = ImcApi.IMC_StartHoming(MotionMaster.ControllerId, (short)Id, ref homingPara);
            if (ret != ImcApi.EXE_SUCCESS)
            {
                log.Error($"{Name} IMC_StartHoming failed 0x{ret:X8}");
                isHomingStarting = false;
                isHomingActive = false;
                return false;
            }

            return true;
        }

        protected override void UpdateAxisStatus()
        {
            if (MotionMaster == null) return;
            if (IsConnected == false) return;

            int[] status = new int[1];
            ImcApi.IMC_GetAxSts(MotionMaster.ControllerId, (short)Id, status);

            ((MotionStatus)Status).IsAlarm = (status[0] & (int)EInovanceAxisStatus.AX_ALARM) != 0;
            ((MotionStatus)Status).IsMotionOn = (status[0] & (int)EInovanceAxisStatus.AX_MOTION_ON) != 0;
            ((MotionStatus)Status).IsMotioning = (status[0] & (int)EInovanceAxisStatus.AX_BUSY) != 0;
            ((MotionStatus)Status).HwPosLimitDetect = (status[0] & (int)EInovanceAxisStatus.AX_POS_LIMIT) != 0;
            ((MotionStatus)Status).HwNegLimitDetect = (status[0] & (int)EInovanceAxisStatus.AX_NEG_LIMIT) != 0;
            ((MotionStatus)Status).HwHomeSensorDetect = (status[0] & (int)EInovanceAxisStatus.AX_HOME) != 0;

            short homingSts = 0;
            ImcApi.IMC_GetHomingStatus(MotionMaster.ControllerId, (short)Id, ref homingSts);

            bool isHomeDone = homingSts == ImcApi.HOME_SUCESS;
            if (isHomingStarting)
            {
                if (isHomeDone == false || Environment.TickCount64 - homingStartTick > HomingStartGraceMs)
                    isHomingStarting = false;
                else
                    isHomeDone = false;
            }
            ((MotionStatus)Status).IsHomeDone = isHomeDone;

            if (IsCyclic)
            {
                // isHomingStarting is cleared on the first status read, before the card reports the homing in progress.
                // The homing is kept until the card reports it in progress then finished (or it never starts within the grace time)
                if (isHomingActive)
                {
                    if (homingSts == ImcApi.HOME_IN_PROGRESS)
                        isHomingSeenInProgress = true;
                    else if (isHomingSeenInProgress || Environment.TickCount64 - homingStartTick > HomingStartGraceMs)
                        isHomingActive = false;
                }

                bool isHoming = isHomingActive || isHomingStarting || homingSts == ImcApi.HOME_IN_PROGRESS;
                bool isJogStarting = Environment.TickCount64 - jogStartTick < JogStartGraceMs;
                UpdateCycleMode(Status.IsMotionOn, Status.IsMotioning || isHoming || isJogStarting);
                ((MotionStatus)Status).ActualPosition = PulseToMM(ReadCyclePosition());
            }
            else
            {
                double[] actualPos = new double[1];
                ImcApi.IMC_GetAxEncPos(MotionMaster.ControllerId, (short)Id, actualPos);
                ((MotionStatus)Status).ActualPosition = PulseToMM((int)actualPos[0]);
            }

            int errorPos = 0;
            ImcApi.IMC_GetAxErrorPos(MotionMaster.ControllerId, (short)Id, ref errorPos);
            ((MotionStatus)Status).PositionError = PulseToMM(errorPos);
        }

        public override bool ClearPosition()
        {
            if (MotionMaster == null) return false;
            if (IsConnected == false) return false;

            ImcApi.IMC_SetAxCurPos(MotionMaster.ControllerId, (short)Id, 0);
            if (IsCyclic)
            {
                lock (cycleLock)
                {
                    if (isCycleMode) ImcApi.IMC_SetCycleMoveCurPos(MotionMaster.ControllerId, (short)Id, 0);
                    refCyclePos = 0;
                    refEncPos = ReadEncPos();
                    hasCycleRef = true;
                }
            }

            return true;
        }

        public override bool IsOnPosition(double dPosition)
        {
            if (IsCyclic == false) return base.IsOnPosition(dPosition);

            double cycle = parameter.CycleDistance;
            double diff = (Status.ActualPosition - dPosition) % cycle;
            if (diff > cycle / 2) diff -= cycle;
            else if (diff < -cycle / 2) diff += cycle;

            return (Math.Abs(diff) < allowPositionDiff) & (Status.IsMotioning == false);
        }

        #region Privates
        private bool IsCyclic => parameter.CycleDistance > 0;
        private int CyclePulse => (int)Math.Round(parameter.CycleDistance * parameter.Pulse / parameter.Unit);

        private int WrapPulse(long pulse)
        {
            long wrapped = pulse % CyclePulse;
            if (wrapped < 0) wrapped += CyclePulse;
            return (int)wrapped;
        }

        private int ReadEncPos()
        {
            double[] encPos = new double[1];
            ImcApi.IMC_GetAxEncPos(MotionMaster.ControllerId, (short)Id, encPos);
            return unchecked((int)(long)encPos[0]);
        }
       
        private void UpdateCycleMode(bool isMotionOn, bool isBusy)
        {
            if (isMotionOn == false)
            {
                isCycleMode = false;
                return;
            }

            if (isCycleMode == false && isBusy == false) EnterCycleMode();
        }

        private bool EnterCycleMode()
        {
            lock (cycleLock)
            {
                if (isCycleMode) return true;

                int currentPos = ReadCyclePosition();

                uint ret = ImcApi.IMC_SetCycleMovePara(MotionMaster.ControllerId, (short)Id, CyclePulse);
                if (ret == ImcApi.EXE_SUCCESS)
                    ret = ImcApi.IMC_SetCycleMoveCurPos(MotionMaster.ControllerId, (short)Id, currentPos);

                if (ret != ImcApi.EXE_SUCCESS)
                {
                    if (ret != lastCycleError) log.Error($"{Name} enter cyclic mode failed 0x{ret:X8}");
                    lastCycleError = ret;
                    return false;
                }

                lastCycleError = 0;
                isCycleMode = true;
                //log.Info($"{Name} cyclic mode on, cycleDis {CyclePulse} pulse, position {currentPos} pulse");
                return true;
            }
        }

        private int ReadCyclePosition()
        {
            lock (cycleLock)
            {
                int encPos = ReadEncPos();

                int cycleEncPos = 0;
                if (isCycleMode && ImcApi.IMC_GetCycleMoveEncPos(MotionMaster.ControllerId, (short)Id, ref cycleEncPos) == ImcApi.EXE_SUCCESS)
                {
                    refCyclePos = cycleEncPos;
                    refEncPos = encPos;
                    hasCycleRef = true;
                    return cycleEncPos;
                }

                if (hasCycleRef == false) return WrapPulse(encPos);

                return WrapPulse((long)refCyclePos + unchecked(encPos - refEncPos));
            }
        }

        private bool StartCycleMove(int distance)
        {
            uint ret = ImcApi.IMC_StartCycleMove(MotionMaster.ControllerId, (short)Id, distance, 1);
            if ((ret & 0xFFFF) == 0x00F4)
            {
                isCycleMode = false;
                if (EnterCycleMode())
                    ret = ImcApi.IMC_StartCycleMove(MotionMaster.ControllerId, (short)Id, distance, 1);
            }

            if (ret != ImcApi.EXE_SUCCESS)
            {
                log.Error($"{Name} IMC_StartCycleMove {distance} failed 0x{ret:X8}");
                return false;
            }

            return true;
        }

        private readonly ILog log = LogManager.GetLogger("MotionInovance");
        private readonly object cycleLock = new object();
        private volatile bool isCycleMode;
        private bool hasCycleRef;
        private int refCyclePos;
        private int refEncPos;
        private uint lastCycleError;

        private readonly MotionInovanceParameter parameter;
        private const long HomingStartGraceMs = 1000;
        private const long JogStartGraceMs = 500;
        private long jogStartTick;
        private volatile bool isHomingStarting;
        private volatile bool isHomingActive;
        private bool isHomingSeenInProgress;
        private long homingStartTick;
        #endregion
    }
}
