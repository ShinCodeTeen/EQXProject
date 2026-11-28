using EQX.Core.Interlock;
using EQX.Core.Motion;
using EQX.Core.Robot;
using EQX.Motion.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Motion
{
    public class CartesianRobotBase :IRobotMotion
    {
        public int Id { get; init; }
        public string Name { get; init; }
        private CancellationTokenSource cts;
        public IReadOnlyList<IMotion> Axes { get; }

        public IRobotKinematic Kinematic { get; set; }

        public IRobotParameter Parameter { get; }

        public IRobotStatus Status { get; }
        public CartesianRobotBase(int id, string name, IReadOnlyList<IMotion> axes, IRobotParameter parameter, IRobotKinematic kinematic)
        {
            Id = id;
            Name = name;
            Axes = axes;
            Parameter = parameter;
            Kinematic = kinematic;
            Status = new RobotStatus();
            cts = new CancellationTokenSource();
            Task.Factory.StartNew(async () =>
            {
                while (true)
                {
                    UpdateRobotStatus();
                    await Task.Delay(50);
                }
            }, cts.Token);
        }
        #region Implementation
        public bool Connect()
        {
            return ActualConnect();
        }

        public bool Disconnect()
        {
            return ActualDisconnect();
        }
        public virtual bool IsConnected { get; protected set; }

        public bool Initialization()
        {
            return ActualInitialization();
        }

        public bool MotionOff()
        {
            return ActualMotionOff();
        }

        public bool MotionOn()
        {
            return ActualMotionOn();
        }
        public bool SearchOrigin()
        {
            if (!CheckReadyToMove("SearchOrigin", null, checkHome: false,checkMoving: true))
                return false;
            return ActualSearchOrigin();
        }
        public bool Stop()
        {
            return ActualStop();
        }
        public bool AlarmReset()
        {
            return ActualAlarmReset();
        }
        #region Position and Limits Validation
        public string LastError { get; protected set; } = string.Empty;

        public event Action<string>? OnMotionRejected;

        /// <summary>
        /// Kiểm tra 6 điều kiện an toàn trước khi robot thực hiện di chuyển:
        /// 1. IsConnected (Kết nối controller)
        /// 2. IsAlarm (Không có trục nào bị Alarm)
        /// 3. IsServoOn (Tất cả các trục đã bật Servo)
        /// 4. IsMoving (Robot không bận chạy lệnh khác)
        /// 5. IsHomeDone (Tất cả các trục đã hoàn thành Homing - với lệnh Cartesian)
        /// 6. Target Position (Tọa độ đích trong CartesianLimits & góc khớp trong JointLimits)
        /// </summary>
        public bool CheckReadyToMove(string actionName, double[]? targetCartesian = null, bool checkHome = true, bool checkMoving = true)
        {
            UpdateRobotStatus();

            // 1. Kiểm tra kết nối
            if (!IsConnected || Axes == null || Axes.Count == 0 || Axes.Any(a => !a.IsConnected))
            {
                RejectMotion(actionName, $"{Name}: Robot is not connected");
                return false;
            }

            // 2. Kiểm tra Alarm servo
            if (Status.IsAlarm || Axes.Any(a => a.Status.IsAlarm))
            {
                RejectMotion(actionName, $"{Name}: Robot is in Alarm state");
                return false;
            }

            // 3. Kiểm tra Servo ON
            if (!Status.IsServoOn || Axes.Any(a => !a.Status.IsMotionOn))
            {
                RejectMotion(actionName, $"{Name}: Robot servo is OFF");
                return false;
            }

            // 4. Kiểm tra robot có đang bận chạy lệnh khác hay không
            if (checkMoving && (Status.IsMoving || Axes.Any(a => a.Status.IsMotioning)))
            {
                RejectMotion(actionName, $"{Name}: Robot is moving");
                return false;
            }

            // 5. Kiểm tra Homing (bắt buộc với các chuyển động trong không gian Cartesian)
            if (checkHome && (!Status.IsHomeDone || Axes.Any(a => !a.Status.IsHomeDone)))
            {
                RejectMotion(actionName, $"{Name}: Robot is not homed yet");
                return false;
            }

            // 6. Kiểm tra tọa độ đích (Cartesian Limits & Joint Limits)
            if (targetCartesian != null)
            {
                if (!CheckTargetPosition(targetCartesian, out _))
                {
                    RejectMotion(actionName, $"{Name}: Target out of limit!");
                    return false;
                }
            }

            LastError = string.Empty;
            return true;
        }

        private void RejectMotion(string actionName, string errorMessage)
        {
            LastError = errorMessage;
            InterlockMonitor.InterlockBlocked(this, actionName, errorMessage);
            OnMotionRejected?.Invoke(errorMessage);
        }

        /// <summary>
        /// Kiểm tra tọa độ Cartesian có nằm trong giới hạn cho phép hay không
        /// </summary>
        public bool CheckCartesianLimits(double[] cartesianPositions)
        {
            if (cartesianPositions == null || Parameter == null)
                return false;

            if (Parameter.MinCartesianLimits == null || Parameter.MaxCartesianLimits == null)
                return true;

            int checkCount = Math.Min(cartesianPositions.Length,
                Math.Min(Parameter.MinCartesianLimits.Length, Parameter.MaxCartesianLimits.Length));

            for (int i = 0; i < checkCount; i++)
            {
                if (cartesianPositions[i] < Parameter.MinCartesianLimits[i] ||
                    cartesianPositions[i] > Parameter.MaxCartesianLimits[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Kiểm tra góc quay các khớp có nằm trong giới hạn cho phép hay không
        /// </summary>
        public bool CheckJointLimits(double[] jointPositions)
        {
            if (jointPositions == null || Parameter == null)
                return false;

            if (Parameter.JointMinLimits == null || Parameter.JointMaxLimits == null)
                return true;

            int checkCount = Math.Min(jointPositions.Length,
                Math.Min(Parameter.JointMinLimits.Length, Parameter.JointMaxLimits.Length));

            for (int i = 0; i < checkCount; i++)
            {
                if (jointPositions[i] < Parameter.JointMinLimits[i] ||
                    jointPositions[i] > Parameter.JointMaxLimits[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Kiểm tra tọa độ và góc quay của điểm đến
        public bool CheckTargetPosition(double[] cartesianPositions, out double[] targetJoints)
        {
            targetJoints = Array.Empty<double>();

            if (!CheckCartesianLimits(cartesianPositions))
                return false;

            if (Kinematic == null || !Kinematic.InverseKinematics(cartesianPositions, out targetJoints))
                return false;

            if (!CheckJointLimits(targetJoints))
                return false;

            return true;
        }
        #endregion

        #region Robot Movements
        public bool MovePtp(double[] cartesianPositions, double vel)
        {
            if (!CheckReadyToMove("Move PTP", cartesianPositions, checkHome: true, checkMoving: true))
                return false;
            bool result = ActualMovePtp(cartesianPositions, vel);
            if (result)
            {
                ((RobotStatus)Status).IsMoving = true; 
            }
            return result;
        }

        public bool MoveLinear(double[] cartesianPositions, double vel)
        {
            if (!CheckReadyToMove("Move Linear", cartesianPositions, checkHome: true, checkMoving: true))
                return false;
            bool result = ActualMoveLinear(cartesianPositions, vel);
            if (result)
            {
                ((RobotStatus)Status).IsMoving = true;
            }
            return result;
        }

        public bool MoveCircular(double[] endPositions, double arcHeight, double vel)
        {
            if (!CheckReadyToMove("Move Circular", endPositions, checkHome: true, checkMoving: true))
                return false;
            bool result = ActualMoveCircular(endPositions, arcHeight, vel);
            if (result)
            {
                ((RobotStatus)Status).IsMoving = true;
            }
            return result;
        }

        public void MoveJogCartesian(ECoordinate coordinate, bool isPositive, double vel)
        {
            if (!CheckReadyToMove("Jog Cartesian", targetCartesian: null, checkHome: true, checkMoving: false))
                return;

            ActualMoveJogCartesian(coordinate, isPositive, vel);
        }

        public void MoveJogJoint(int axisIndex, bool isPositive, double vel)
        {
            if (!CheckReadyToMove("Jog Joint", targetCartesian: null, checkHome: false, checkMoving: false))
                return;

            ActualMoveJogJoint(axisIndex, isPositive, vel);
        }
        #endregion
        #endregion

        #region Virtual Method
        public virtual bool ActualConnect()
        {
            return true;
        }
        public virtual bool ActualDisconnect()
        {
            return true;
        }
        public virtual bool ActualInitialization()
        {
            return true;
        }
        public virtual bool ActualMotionOff()
        {
            return true;
        }
        public virtual bool ActualMotionOn()
        {
            return true;
        }
        public virtual bool ActualSearchOrigin()
        {
            return true;
        }
        public virtual bool ActualStop()
        {
            return true;
        }
        public virtual bool ActualAlarmReset()
        {
            if (Axes == null || Axes.Count == 0) return true;
            bool res = true;
            foreach (var axis in Axes)
            {
                res &= axis.AlarmReset();
            }
            return res;
        }
        public virtual bool ActualMovePtp(double[] cartesianPositions,double vel)
        {
            return true;
        }
        public virtual bool ActualMoveLinear(double[] cartesianPositions, double vel)
        {
            return true;
        }
        public virtual bool ActualMoveCircular(double[] endPositions, double arcHeight, double vel)
        {
            return true;
        }
        public virtual void ActualMoveJogCartesian(ECoordinate coordinate, bool isPositive, double vel)
        {
        }
        public virtual void ActualMoveJogJoint(int axisIndex, bool isPositive, double vel)
        {
        }
        public virtual void UpdateRobotStatus()
        {
        }

        #endregion
        public bool IsOnPosition(double[] dPositions, double allowdiff = 0.5)
        {
            for (int i = 0; i < Kinematic.CartesianAxisCount; i++)
            {
                if (Math.Abs(Status.CurrentCartesianPosition[i] - dPositions[i]) > allowdiff)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
