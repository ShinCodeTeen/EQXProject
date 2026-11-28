using EQX.Core.Motion;
using EQX.Core.Robot;
#if USE_WMX
using EQX.Motion.ByVendor.WMX;
#endif
using EQX.Motion.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace EQX.Motion.Robot
{
    public class RobotDeltaTwoAxis : CartesianRobotBase
    {
        private readonly IMotionMaster? _injectedMotionMaster;

        #region Constructor
        public RobotDeltaTwoAxis(
            int id, 
            string name, 
            IReadOnlyList<IMotion> axes, 
            IRobotParameter parameter, 
            IRobotKinematic kinematic,
            IMotionMaster? motionMaster = null)
            : base(id, name, axes, parameter, kinematic)
        {
            _injectedMotionMaster = motionMaster;
            ((RobotStatus)Status).CurrentJointPosition = new double[Kinematic.JointCount];
            ((RobotStatus)Status).CurrentCartesianPosition = new double[Kinematic.CartesianAxisCount];
        }
        #endregion

        #region Motion Master Helper
        private IMotionMaster? GetMotionMaster()
        {
            if (_injectedMotionMaster != null)
                return _injectedMotionMaster;

#if USE_WMX
            if (Axes != null && Axes.Count > 0 && Axes[0] is MotionWmx motionWmx)
            {
                return motionWmx.MotionMaster;
            }
#endif
            return null;
        }
        #endregion

        public override bool IsConnected
        {
            get
            {
                if (Axes == null || Axes.Count == 0) return false;
                return Axes.All(axis => axis.IsConnected);
            }
        }

        public override void UpdateRobotStatus()
        {
            ((RobotStatus)Status).IsConnected = IsConnected;
            if (!((RobotStatus)Status).IsConnected)
                return;
            if (((RobotStatus)Status).CurrentJointPosition == null)
            {
                ((RobotStatus)Status).CurrentJointPosition = new double[Kinematic.JointCount];
            }
            ((RobotStatus)Status).HwHomeSensorDetect = true;
            ((RobotStatus)Status).IsServoOn = true;
            ((RobotStatus)Status).IsHomeDone = true;
            ((RobotStatus)Status).IsMoving = false;
            ((RobotStatus)Status).IsAlarm = false;

            for (int i = 0; i < Axes.Count; i++)
            {
                var axis = Axes[i];
                ((RobotStatus)Status).CurrentJointPosition[i] = axis.Status.ActualPosition;
                ((RobotStatus)Status).HwHomeSensorDetect &= axis.Status.HwHomeSensorDetect;
                ((RobotStatus)Status).IsServoOn &= axis.Status.IsMotionOn;
                ((RobotStatus)Status).IsHomeDone &= axis.Status.IsHomeDone;
                ((RobotStatus)Status).IsMoving |= axis.Status.IsMotioning;
                ((RobotStatus)Status).IsAlarm |= axis.Status.IsAlarm;
            }

            if (Kinematic.ForwardKinematics(((RobotStatus)Status).CurrentJointPosition, out double[] currentCartesianPosition))
            {
                ((RobotStatus)Status).CurrentCartesianPosition = currentCartesianPosition;
            }
        }

        public override bool ActualMotionOn()
        {
            foreach (var axe in Axes)
            {
                if (!axe.MotionOn())
                {
                    return false;
                }
            }
            return true;
        }

        public override bool ActualMotionOff()
        {
            foreach (var axe in Axes)
            {
                if (!axe.MotionOff())
                {
                    return false;
                }
            }
            return true;
        }

        public override bool ActualStop()
        {
            bool res = true;
            foreach (var axe in Axes)
            {
                res &= axe.Stop(false);
            }
            return res;
        }

        #region Robot Actual Movements
        /// <summary>
        /// Di chuyển PTP trong không gian khớp
        /// </summary>
        public override bool ActualMovePtp(double[] cartesianPositions, double vel)
        {
            if (!Kinematic.InverseKinematics(cartesianPositions, out double[] targetJoints))
                return false;

            var motionMaster = GetMotionMaster();
            if (motionMaster == null)
                return false;

            int[] axisIds = new[] { Axes[0].Id, Axes[1].Id };
            double[] targetPulses = new[]
            {
                UserUnitToPulse(targetJoints[0]),
                UserUnitToPulse(targetJoints[1])
            };

            double velPulse = UserUnitToPulse(vel);
            double accPulse = ResolveAcceleration(velPulse, Axes[0].Parameter.Acceleration);
            double decPulse = ResolveAcceleration(velPulse, Axes[0].Parameter.Deceleration);

            return motionMaster.StartLinearInterpolation(axisIds, targetPulses, velPulse, accPulse, decPulse);
        }

        /// <summary>
        /// Di chuyển nội suy đường thẳng trong không gian Cartesian 
        /// </summary>
        public override bool ActualMoveLinear(double[] cartesianPositions, double vel)
        {
            double LinearStepSize = 0.2;
            double x0 = Status.CurrentCartesianPosition[0];
            double z0 = Status.CurrentCartesianPosition[1];
            double x1 = cartesianPositions[0];
            double z1 = cartesianPositions[1];

            double dx = x1 - x0;
            double dz = z1 - z0;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance < 1e-6)
                return true;

            int steps = (int)Math.Ceiling(distance / LinearStepSize);
            if (steps < 2) steps = 2;
            if (steps > 1000) steps = 1000;

            List<double[]> jointTrajectory = new List<double[]>(steps + 1);

            // Bổ sung điểm chạy đầu tiên là vị trí góc hiện tại
            jointTrajectory.Add(new double[] { Axes[0].Status.ActualPosition, Axes[1].Status.ActualPosition });

            for (int i = 1; i <= steps; i++)
            {
                double ratio = (double)i / steps;
                double[] intermediateCartesian = new double[]
                {
                    x0 + ratio * dx,
                    z0 + ratio * dz
                };

                if (!CheckCartesianLimits(intermediateCartesian))
                {
                    return false;
                }

                if (!Kinematic.InverseKinematics(intermediateCartesian, out double[] jointPositions))
                {
                    return false;
                }

                if (!CheckJointLimits(jointPositions))
                {
                    return false;
                }

                jointTrajectory.Add(jointPositions);
            }

            double linVelocity = UserUnitToPulse(vel);

            return MoveListPoint(jointTrajectory,linVelocity);
        }
        /// <summary>
        /// Di chuyển cung tròn dạng cầu vồng 
        /// </summary>
        public override bool ActualMoveCircular(double[] endPositions, double arcHeight, double vel)
        {
            double x0 = Status.CurrentCartesianPosition[0];
            double z0 = Status.CurrentCartesianPosition[1];
            double xe = endPositions[0];
            double ze = endPositions[1];

            // 1. Tự động tính điểm trung gian đỉnh vòm (Via)
            double xv = (x0 + xe) / 2.0;
            double zv = Math.Max(z0, ze) + arcHeight;

            // 2. Tìm tâm C(xc, zc) và bán kính R qua 3 điểm P0, Pv, Pe
            double a1 = xv - x0, b1 = zv - z0;
            double a2 = xe - xv, b2 = ze - zv;
            double c1 = (xv * xv - x0 * x0 + zv * zv - z0 * z0) / 2.0;
            double c2 = (xe * xe - xv * xv + ze * ze - zv * zv) / 2.0;

            double det = a1 * b2 - a2 * b1;
            if (Math.Abs(det) < 1e-6)
            {
                return MoveLinear(endPositions, vel);
            }

            double xc = (c1 * b2 - c2 * b1) / det;
            double zc = (a1 * c2 - a2 * c1) / det;
            double radius = Math.Sqrt((x0 - xc) * (x0 - xc) + (z0 - zc) * (z0 - zc));

            // 3. Tính góc quét
            double theta0 = Math.Atan2(z0 - zc, x0 - xc);
            double thetaV = Math.Atan2(zv - zc, xv - xc);
            double thetaE = Math.Atan2(ze - zc, xe - xc);

            double dThetaV = (thetaV - theta0) % (2 * Math.PI);
            if (dThetaV < 0) dThetaV += 2 * Math.PI;

            double dThetaE = (thetaE - theta0) % (2 * Math.PI);
            if (dThetaE < 0) dThetaE += 2 * Math.PI;

            double sweepAngle = (dThetaV < dThetaE) ? dThetaE : -(2 * Math.PI - dThetaE);

            // 4. Rời rạc hóa cung tròn
            double arcLength = radius * Math.Abs(sweepAngle);
            if (arcLength < 1e-6) return true;

            double stepSize = 0.5; // mm
            int steps = (int)Math.Ceiling(arcLength / stepSize);
            if (steps < 2) steps = 2;
            if (steps > 2000) steps = 2000;

            List<double[]> jointTrajectory = new List<double[]>(steps + 1);
            jointTrajectory.Add(new double[] { Axes[0].Status.ActualPosition, Axes[1].Status.ActualPosition });

            for (int i = 1; i <= steps; i++)
            {
                double ratio = (double)i / steps;
                double angle = theta0 + ratio * sweepAngle;

                double[] intermediateCartesian = new double[]
                {
                    xc + radius * Math.Cos(angle),
                    zc + radius * Math.Sin(angle)
                };

                // 1. Kiểm tra tọa độ Cartesian nằm trong giới hạn an toàn
                if (!CheckCartesianLimits(intermediateCartesian))
                {
                    return false;
                }

                // 2. Giải nghịch đảo động học
                if (!Kinematic.InverseKinematics(intermediateCartesian, out double[] jointPositions))
                {
                    // Tọa độ nằm ngoài vùng với
                    return false;
                }

                // 3. BẢO VỆ GÓC TRỤC: Kiểm tra giới hạn góc từ Parameter
                if (!CheckJointLimits(jointPositions))
                {
                    // Quỹ đạo vượt quá góc cho phép của cánh tay
                    return false;
                }

                jointTrajectory.Add(jointPositions);
            }

            // 6. Chạy CSpline trên WMX3
            double linVelocity = UserUnitToPulse(vel);
            return MoveListPoint(jointTrajectory, linVelocity);
        }

        /// <summary>
        /// Chạy Jog liên tục theo trục tọa độ Cartesian
        /// </summary>
        public override void ActualMoveJogCartesian(ECoordinate coordinate, bool isPositive, double vel)
        {
            double dx = 0, dz = 0;
            switch (coordinate)
            {
                case ECoordinate.X:
                    dx = isPositive ? 1.0 : -1.0;
                    break;
                case ECoordinate.Z:
                    dz = isPositive ? 1.0 : -1.0;
                    break;
                default:
                    throw new NotImplementedException($"Jogging for coordinate {coordinate} is not implemented.");
            }

            double x0 = Status.CurrentCartesianPosition[0];
            double z0 = Status.CurrentCartesianPosition[1];
            double maxDistance = 300.0;
            double stepSize = 0.5;
            int maxSteps = (int)(maxDistance / stepSize);

            List<double[]> jointTrajectory = new List<double[]>();
            jointTrajectory.Add(new double[] { Axes[0].Status.ActualPosition, Axes[1].Status.ActualPosition });

            for (int i = 1; i <= maxSteps; i++)
            {
                double xi = x0 + i * stepSize * dx;
                double zi = z0 + i * stepSize * dz;

                double[] pt = new double[] { xi, zi };

                if (!CheckCartesianLimits(pt))
                {
                    break;
                }

                if (!Kinematic.InverseKinematics(pt, out double[] joints))
                {
                    break;
                }

                if (!CheckJointLimits(joints))
                {
                    break;
                }

                jointTrajectory.Add(joints);
            }

            if (jointTrajectory.Count >= 2)
            {
                double jogVelocity = UserUnitToPulse(vel);
                MoveListPoint(jointTrajectory, jogVelocity);
            }
        }

        /// <summary>
        /// Chạy Jog theo từng trục khớp
        /// </summary>
        public override void ActualMoveJogJoint(int axisIndex, bool isPositive, double vel)
        {
            Axes[axisIndex].MoveJog(vel, isPositive);
        }

        /// <summary>
        /// Thực thi chuỗi điểm nội suy liên tục trên bộ điều khiển
        /// </summary>
        public bool MoveListPoint(List<double[]> jointTrajectory, double velocity)
        {
            var motionMaster = GetMotionMaster();
            if (motionMaster == null || jointTrajectory == null || jointTrajectory.Count == 0)
                return false;

            int[] axisIds = new[] { Axes[0].Id, Axes[1].Id };
            double accPulse = ResolveAcceleration(velocity, Axes[0].Parameter.Acceleration);
            double decPulse = ResolveAcceleration(velocity, Axes[0].Parameter.Deceleration);

            var pulseTrajectory = new List<double[]>(jointTrajectory.Count);
            for (int i = 0; i < jointTrajectory.Count; i++)
            {
                pulseTrajectory.Add(new double[]
                {
                    UserUnitToPulse(jointTrajectory[i][0]),
                    UserUnitToPulse(jointTrajectory[i][1])
                });
            }

            return motionMaster.StartContinuousTrajectory(this.Id, axisIds, pulseTrajectory, velocity, accPulse, decPulse);
        }
        #endregion
        /// <summary>
        /// Thực thi Homing cho robot
        /// </summary>
        public override bool ActualSearchOrigin()
        {
            foreach (var axis in Axes)
            {
                if (!axis.SearchOrigin())
                    return false;
            }
            return true;
        }

        private double UserUnitToPulse(double userUnit)
        {
            return userUnit / Axes[0].Parameter.Unit * Axes[0].Parameter.Pulse * Axes[0].Parameter.ReduceGearRatio;
        }
        private double ResolveAcceleration(double velocity, double accelerationOrSeconds)
        {
            return Math.Abs(velocity) / accelerationOrSeconds;
        }
    }
}
