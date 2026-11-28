using EQX.Core.Motion;
using EQX.Core.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
#if USE_WMX
using WMX3ApiCLR;
#endif

namespace EQX.Motion.Robot
{
    public class SimulationRobot : CartesianRobotBase
    {
        private CancellationTokenSource? _moveCts;
        private CancellationTokenSource? _jogCts;
        private volatile bool _isMoving;

        public SimulationRobot(int id, string name, IReadOnlyList<IMotion> axes, IRobotParameter parameter, IRobotKinematic kinematic)
            : base(id, name, axes, parameter, kinematic)
        {
            ((RobotStatus)Status).CurrentJointPosition = new double[Kinematic.JointCount];
            ((RobotStatus)Status).CurrentCartesianPosition = new double[Kinematic.CartesianAxisCount];
        }

        public override bool IsConnected => Axes != null && Axes.Count > 0 && Axes.All(axis => axis.IsConnected);

        public override void UpdateRobotStatus()
        {
            ((RobotStatus)Status).IsConnected = IsConnected;
            if (!((RobotStatus)Status).IsConnected)
                return;

            ((RobotStatus)Status).HwHomeSensorDetect = true;
            ((RobotStatus)Status).IsServoOn = true;
            ((RobotStatus)Status).IsHomeDone = true;
            ((RobotStatus)Status).IsMoving = _isMoving;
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

        public override bool ActualMovePtp(double[] cartesianPositions, double vel)
        {
            if (!Kinematic.InverseKinematics(cartesianPositions, out double[] targetJoints))
                return false;

            StartSimulationMoveTracking(targetJoints, vel);

            for (int i = 0; i < Axes.Count && i < targetJoints.Length; i++)
            {
                if (!Axes[i].MoveAbs(targetJoints[i], vel))
                {
                    _moveCts?.Cancel();
                    _isMoving = false;
                    return false;
                }
            }
            return true;
        }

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

            return SimulationMoveListPoint(jointTrajectory, vel);
        }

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

                // Kiểm tra tọa độ Cartesian nằm trong giới hạn an toàn
                if (!CheckCartesianLimits(intermediateCartesian))
                {
                    return false;
                }

                // Giải nghịch đảo động học
                if (!Kinematic.InverseKinematics(intermediateCartesian, out double[] jointPositions))
                {
                    return false;
                }

                // Kiểm tra giới hạn góc từ Parameter
                if (!CheckJointLimits(jointPositions))
                {
                    return false;
                }

                jointTrajectory.Add(jointPositions);
            }

            return SimulationMoveListPoint(jointTrajectory, vel);
        }

        public override void ActualMoveJogCartesian(ECoordinate coordinate, bool isPositive, double vel)
        {
            _jogCts?.Cancel();
            _jogCts = new CancellationTokenSource();
            var token = _jogCts.Token;
            _isMoving = true;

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
                    return;
            }

            double speed = vel > 0 ? vel : 50.0;

            Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        await Task.Delay(20, token);

                        double currentX = Status.CurrentCartesianPosition[0];
                        double currentZ = Status.CurrentCartesianPosition[1];

                        // Nhích vị trí đúng theo trục chỉ định (trục còn lại giữ nguyên 100%)
                        double nextX = currentX + dx * speed * 0.02;
                        double nextZ = currentZ + dz * speed * 0.02;

                        double[] nextCartesian = new double[] { nextX, nextZ };

                        // Dừng nếu chạm giới hạn Cartesian
                        if (!CheckCartesianLimits(nextCartesian))
                            break;

                        // Giải động học nghịch ra góc các khớp tương ứng
                        if (!Kinematic.InverseKinematics(nextCartesian, out double[] targetJoints))
                            break;

                        // Dừng nếu chạm giới hạn góc khớp
                        if (!CheckJointLimits(targetJoints))
                            break;

                        // Cập nhật vị trí góc cho từng trục
                        for (int i = 0; i < Axes.Count && i < targetJoints.Length; i++)
                        {
                            ((MotionStatus)Axes[i].Status).ActualPosition = targetJoints[i];
                        }
                    }
                }
                catch (OperationCanceledException) { }
                finally
                {
                    _isMoving = false;
                }
            }, token);
        }

        public override void ActualMoveJogJoint(int axisIndex, bool isPositive, double vel)
        {
            if (axisIndex < 0 || axisIndex >= Axes.Count)
                return;

            _jogCts?.Cancel();
            _jogCts = new CancellationTokenSource();
            var token = _jogCts.Token;
            _isMoving = true;

            double direct = isPositive ? 1.0 : -1.0;
            double speed = vel > 0 ? vel : Axes[axisIndex].Parameter.Velocity;
            if (speed <= 0) speed = 30.0;

            Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        await Task.Delay(20, token);

                        double step = direct * speed * 0.02;
                        double targetPos = Axes[axisIndex].Status.ActualPosition + step;

                        // Dừng nếu chạm giới hạn góc trục
                        if (Parameter?.JointMinLimits != null && Parameter?.JointMaxLimits != null &&
                            axisIndex < Parameter.JointMinLimits.Length && axisIndex < Parameter.JointMaxLimits.Length)
                        {
                            if (targetPos < Parameter.JointMinLimits[axisIndex] || targetPos > Parameter.JointMaxLimits[axisIndex])
                                break;
                        }

                        ((MotionStatus)Axes[axisIndex].Status).ActualPosition = targetPos;
                    }
                }
                catch (OperationCanceledException) { }
                finally
                {
                    _isMoving = false;
                }
            }, token);
        }

        public override bool ActualSearchOrigin()
        {
            _jogCts?.Cancel();
            _moveCts?.Cancel();
            _moveCts = new CancellationTokenSource();
            var token = _moveCts.Token;
            _isMoving = true;

            ((RobotStatus)Status).IsHomeDone = false;
            foreach (var axis in Axes)
            {
                axis.SearchOrigin();
            }

            Task.Run(async () =>
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        await Task.Delay(50, token);
                        if (Axes.All(a => a.Status.IsHomeDone))
                        {
                            break;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                }
                finally
                {
                    if (!token.IsCancellationRequested)
                    {
                        _isMoving = false;
                    }
                }
            }, token);

            return true;
        }

        public override bool ActualStop()
        {
            _jogCts?.Cancel();
            _moveCts?.Cancel();
            _isMoving = false;
            bool res = true;
            foreach (var axe in Axes)
            {
                res &= axe.Stop(false);
            }
            return res;
        }

        public override bool ActualAlarmReset()
        {
            foreach (var axis in Axes)
            {
                axis.AlarmReset();
            }
            return true;
        }

        public bool SimulationMoveListPoint(List<double[]> jointTrajectory, double velocity)
        {
            if (jointTrajectory == null || jointTrajectory.Count == 0)
                return false;

            double[] targetJoints = jointTrajectory[^1];

            StartSimulationMoveTracking(targetJoints, velocity);

            for (int i = 0; i < Axes.Count && i < targetJoints.Length; i++)
            {
                if (!Axes[i].MoveAbs(targetJoints[i], velocity))
                {
                    _moveCts?.Cancel();
                    _isMoving = false;
                    return false;
                }
            }
            return true;
        }

        private void StartSimulationMoveTracking(double[] targetJoints, double vel)
        {
            _moveCts?.Cancel();
            _moveCts = new CancellationTokenSource();
            var token = _moveCts.Token;

            double maxDurationMs = 0;
            for (int i = 0; i < Axes.Count && i < targetJoints.Length; i++)
            {
                double dist = Math.Abs(targetJoints[i] - Axes[i].Status.ActualPosition);
                double axisSpeed = vel > 0 ? vel : Axes[i].Parameter.Velocity;
                if (axisSpeed <= 0) axisSpeed = 100;
                double duration = (dist / axisSpeed) * 1000.0;
                if (duration > maxDurationMs)
                {
                    maxDurationMs = duration;
                }
            }

            _isMoving = true;

            Task.Run(async () =>
            {
                try
                {
                    int elapsed = 0;
                    int maxTimeout = (int)Math.Max(500, maxDurationMs * 1.5 + 500);

                    while (elapsed < maxTimeout && !token.IsCancellationRequested)
                    {
                        await Task.Delay(20, token);
                        elapsed += 20;

                        bool allReached = true;
                        for (int i = 0; i < Axes.Count && i < targetJoints.Length; i++)
                        {
                            if (Math.Abs(Axes[i].Status.ActualPosition - targetJoints[i]) > 0.1)
                            {
                                allReached = false;
                                break;
                            }
                        }

                        if (allReached && elapsed >= maxDurationMs * 0.8)
                        {
                            break;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                }
                finally
                {
                    if (!token.IsCancellationRequested)
                    {
                        _isMoving = false;
                    }
                }
            }, token);
        }

        private int UserUnitToPulse(double userUnit)
        {
            return (int)(userUnit / Axes[0].Parameter.Unit * Axes[0].Parameter.Pulse * Axes[0].Parameter.ReduceGearRatio);
        }

        private double ResolveAcceleration(double velocity, double accelerationOrSeconds)
        {
            return Math.Abs(velocity) / accelerationOrSeconds;
        }
    }
}
