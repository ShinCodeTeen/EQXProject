using EQX.Core.Motion;
using EQX.Core.Robot;
#if USE_WMX
using EQX.Motion.ByVendor.WMX;
#endif
using System;
using System.Collections.Generic;
using System.Linq;

namespace EQX.Motion.Robot
{
    public class RobotUVW : CartesianRobotBase
    {
        private readonly IMotionMaster? _injectedMotionMaster;

        public RobotUVW(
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

        public override bool IsConnected
        {
            get
            {
                if (Axes == null || Axes.Count < 3) return false;
                return Axes.All(axis => axis.IsConnected);
            }
        }

        public override void UpdateRobotStatus()
        {
            ((RobotStatus)Status).IsConnected = IsConnected;
            if (!((RobotStatus)Status).IsConnected)
                return;

            if (((RobotStatus)Status).CurrentJointPosition == null || ((RobotStatus)Status).CurrentJointPosition.Length != Kinematic.JointCount)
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
            foreach (var axis in Axes)
            {
                if (!axis.MotionOn())
                    return false;
            }
            return true;
        }

        public override bool ActualMotionOff()
        {
            foreach (var axis in Axes)
            {
                if (!axis.MotionOff())
                    return false;
            }
            return true;
        }

        public override bool ActualStop()
        {
            bool res = true;
            foreach (var axis in Axes)
            {
                res &= axis.Stop(false);
            }
            return res;
        }

        public override bool ActualSearchOrigin()
        {
            foreach (var axis in Axes)
            {
                if (!axis.SearchOrigin())
                    return false;
            }
            return true;
        }

        public override bool ActualMovePtp(double[] cartesianPositions, double vel)
        {
            if (!Kinematic.InverseKinematics(cartesianPositions, out double[] targetJoints))
                return false;

            var motionMaster = GetMotionMaster();
            if (motionMaster == null)
                return false;

            int[] axisIds = new[] { Axes[0].Id, Axes[1].Id, Axes[2].Id };
            double[] targetPulses = new[]
            {
                UserUnitToPulse(targetJoints[0], Axes[0]),
                UserUnitToPulse(targetJoints[1], Axes[1]),
                UserUnitToPulse(targetJoints[2], Axes[2])
            };

            double velPulse = UserUnitToPulse(vel, Axes[0]);
            double accPulse = ResolveAcceleration(velPulse, Axes[0].Parameter.Acceleration);
            double decPulse = ResolveAcceleration(velPulse, Axes[0].Parameter.Deceleration);

            return motionMaster.StartLinearInterpolation(axisIds, targetPulses, velPulse, accPulse, decPulse);
        }

        public override bool ActualMoveLinear(double[] cartesianPositions, double vel)
        {
            /*double x0 = Status.CurrentCartesianPosition[0];
            double y0 = Status.CurrentCartesianPosition[1];
            double rz0 = Status.CurrentCartesianPosition[2];

            double x1 = cartesianPositions[0];
            double y1 = cartesianPositions[1];
            double rz1 = cartesianPositions[2];

            double dx = x1 - x0;
            double dy = y1 - y0;
            double drz = rz1 - rz0;

            double linearDist = Math.Sqrt(dx * dx + dy * dy);
            double angularDist = Math.Abs(drz);

            if (linearDist < 1e-6 && angularDist < 1e-6)
                return true;

            int stepsLinear = (int)Math.Ceiling(linearDist / 0.2);
            int stepsAngular = (int)Math.Ceiling(angularDist / 0.05);
            int steps = Math.Max(stepsLinear, stepsAngular);
            if (steps < 2) steps = 2;
            if (steps > 1000) steps = 1000;

            List<double[]> jointTrajectory = new List<double[]>(steps + 1);
            jointTrajectory.Add(new double[]
            {
                Axes[0].Status.ActualPosition,
                Axes[1].Status.ActualPosition,
                Axes[2].Status.ActualPosition
            });

            for (int i = 1; i <= steps; i++)
            {
                double ratio = (double)i / steps;
                double[] intermediateCartesian = new double[]
                {
                    x0 + ratio * dx,
                    y0 + ratio * dy,
                    rz0 + ratio * drz
                };

                if (!CheckCartesianLimits(intermediateCartesian))
                    return false;

                if (!Kinematic.InverseKinematics(intermediateCartesian, out double[] jointPositions))
                    return false;

                if (!CheckJointLimits(jointPositions))
                    return false;

                jointTrajectory.Add(jointPositions);
            }

            double linVelocity = UserUnitToPulse(vel, Axes[0]);
            return MoveListPoint(jointTrajectory, linVelocity);*/
            return false;
        }

        public override bool ActualMoveCircular(double[] endPositions, double arcHeight, double vel)
        {
            return false;
        }

        public override void ActualMoveJogCartesian(ECoordinate coordinate, bool isPositive, double vel)
        {
            double dx = 0, dy = 0, drz = 0;
            double maxTravel;
            double stepSize;

            switch (coordinate)
            {
                case ECoordinate.X:
                    dx = isPositive ? 1.0 : -1.0;
                    maxTravel = 20.0;
                    stepSize = 0.2;
                    break;
                case ECoordinate.Y:
                    dy = isPositive ? 1.0 : -1.0;
                    maxTravel = 20.0;
                    stepSize = 0.2;
                    break;
                case ECoordinate.Rz:
                    drz = isPositive ? 1.0 : -1.0;
                    maxTravel = 5.0;
                    stepSize = 0.05;
                    break;
                default:
                    throw new NotImplementedException($"Jogging for coordinate {coordinate} is not supported.");
            }

            double x0 = Status.CurrentCartesianPosition[0];
            double y0 = Status.CurrentCartesianPosition[1];
            double rz0 = Status.CurrentCartesianPosition[2];

            int maxSteps = (int)(maxTravel / stepSize);

            List<double[]> jointTrajectory = new List<double[]>();
            jointTrajectory.Add(new double[]
            {
                Axes[0].Status.ActualPosition,
                Axes[1].Status.ActualPosition,
                Axes[2].Status.ActualPosition
            });

            for (int i = 1; i <= maxSteps; i++)
            {
                double xi = x0 + i * stepSize * dx;
                double yi = y0 + i * stepSize * dy;
                double rzi = rz0 + i * stepSize * drz;

                double[] pt = new double[] { xi, yi, rzi };

                if (!CheckCartesianLimits(pt))
                    break;

                if (!Kinematic.InverseKinematics(pt, out double[] joints))
                    break;

                if (!CheckJointLimits(joints))
                    break;

                jointTrajectory.Add(joints);
            }

            if (jointTrajectory.Count >= 2)
            {
                double jogVelocity = UserUnitToPulse(vel, Axes[0]);
                MoveListPoint(jointTrajectory, jogVelocity);
            }
        }

        public override void ActualMoveJogJoint(int axisIndex, bool isPositive, double vel)
        {
            if (axisIndex >= 0 && axisIndex < Axes.Count)
            {
                Axes[axisIndex].MoveJog(vel, isPositive);
            }
        }

        public bool MoveListPoint(List<double[]> jointTrajectory, double velocity)
        {
            var motionMaster = GetMotionMaster();
            if (motionMaster == null || jointTrajectory == null || jointTrajectory.Count == 0)
                return false;

            int[] axisIds = new[] { Axes[0].Id, Axes[1].Id, Axes[2].Id };
            double accPulse = ResolveAcceleration(velocity, Axes[0].Parameter.Acceleration);
            double decPulse = ResolveAcceleration(velocity, Axes[0].Parameter.Deceleration);

            var pulseTrajectory = new List<double[]>(jointTrajectory.Count);
            for (int i = 0; i < jointTrajectory.Count; i++)
            {
                pulseTrajectory.Add(new double[]
                {
                    UserUnitToPulse(jointTrajectory[i][0], Axes[0]),
                    UserUnitToPulse(jointTrajectory[i][1], Axes[1]),
                    UserUnitToPulse(jointTrajectory[i][2], Axes[2])
                });
            }

            return motionMaster.StartContinuousTrajectory(this.Id, axisIds, pulseTrajectory, velocity, accPulse, decPulse);
        }

        private double UserUnitToPulse(double userUnit, IMotion axis)
        {
            return userUnit / axis.Parameter.Unit * axis.Parameter.Pulse * axis.Parameter.ReduceGearRatio;
        }

        private double ResolveAcceleration(double velocity, double accelerationOrSeconds)
        {
            return Math.Abs(velocity) / accelerationOrSeconds;
        }
    }
}
