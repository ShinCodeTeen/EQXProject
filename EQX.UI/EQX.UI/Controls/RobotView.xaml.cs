using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EQX.Core.Robot;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace EQX.UI.Controls
{
    public partial class RobotView : UserControl
    {
        public static readonly DependencyProperty MaxJogSpeedProperty =
            DependencyProperty.Register(
                nameof(MaxJogSpeed),
                typeof(double),
                typeof(RobotView),
                new PropertyMetadata(100.0));

        public double MaxJogSpeed
        {
            get => (double)GetValue(MaxJogSpeedProperty);
            set => SetValue(MaxJogSpeedProperty, value);
        }

        public RobotManualAdapter Adapter { get; } = new RobotManualAdapter();

        public RobotView()
        {
            InitializeComponent();
            DataContextChanged += (_, args) => Adapter.Robot = args.NewValue as IRobotMotion;
        }
    }

    /// <summary>
    /// Adapts the robot object used by Manual to the bindings and move commands
    /// displayed by RobotTwoAxisView.
    /// </summary>
    public sealed class RobotManualAdapter : ObservableObject
    {
        private IRobotMotion? _robot;
        private INotifyPropertyChanged? _observableStatus;
        private double _targetX;
        private double _targetZ;
        private double _targetTheta1;
        private double _targetTheta2;
        private double _arcHeight = 20.0;

        public RobotManualAdapter()
        {
            MovePtpCommand = new RelayCommand(() => MoveRobot("PTP", (robot, target, velocity) => robot.MovePtp(target, velocity)));
            MoveLinearCommand = new RelayCommand(() => MoveRobot("Linear", (robot, target, velocity) => robot.MoveLinear(target, velocity)));
            MoveCircularCommand = new RelayCommand(MoveCircular);
        }

        public IRobotMotion? Robot
        {
            get => _robot;
            set
            {
                if (ReferenceEquals(_robot, value)) return;

                if (_observableStatus != null)
                {
                    _observableStatus.PropertyChanged -= RobotStatus_PropertyChanged;
                }

                _robot = value;
                _observableStatus = value?.Status as INotifyPropertyChanged;

                if (_observableStatus != null)
                {
                    _observableStatus.PropertyChanged += RobotStatus_PropertyChanged;
                }

                OnPropertyChanged();
                NotifyCurrentPositionChanged();

                if (value?.Status.CurrentCartesianPosition is { Length: >= 2 } current)
                {
                    TargetX = Math.Round(current[0], 3);
                    TargetZ = Math.Round(current[1], 3);
                }
            }
        }

        public double CurrentX => GetCurrentCartesian(0);

        public double CurrentZ => GetCurrentCartesian(1);

        public double Theta1 => GetCurrentJoint(0);

        public double Theta2 => GetCurrentJoint(1);

        public double TargetX
        {
            get => _targetX;
            set
            {
                if (SetProperty(ref _targetX, value))
                {
                    UpdateTargetKinematicsPreview();
                }
            }
        }

        public double TargetZ
        {
            get => _targetZ;
            set
            {
                if (SetProperty(ref _targetZ, value))
                {
                    UpdateTargetKinematicsPreview();
                }
            }
        }

        public double TargetTheta1
        {
            get => _targetTheta1;
            private set => SetProperty(ref _targetTheta1, value);
        }

        public double TargetTheta2
        {
            get => _targetTheta2;
            private set => SetProperty(ref _targetTheta2, value);
        }

        public double ArcHeight
        {
            get => _arcHeight;
            set => SetProperty(ref _arcHeight, value);
        }

        public IRelayCommand MovePtpCommand { get; }

        public IRelayCommand MoveLinearCommand { get; }

        public IRelayCommand MoveCircularCommand { get; }

        private double GetCurrentCartesian(int index)
        {
            double[]? cart = Robot?.Status.CurrentCartesianPosition;
            return cart != null && cart.Length > index ? cart[index] : 0.0;
        }

        private double GetCurrentJoint(int index)
        {
            double[]? joints = Robot?.Status.CurrentJointPosition;
            return joints != null && joints.Length > index ? joints[index] : 0.0;
        }

        private void RobotStatus_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) ||
                e.PropertyName == nameof(IRobotStatus.CurrentCartesianPosition) ||
                e.PropertyName == nameof(IRobotStatus.CurrentJointPosition))
            {
                NotifyCurrentPositionChanged();
            }
        }

        private void NotifyCurrentPositionChanged()
        {
            OnPropertyChanged(nameof(CurrentX));
            OnPropertyChanged(nameof(CurrentZ));
            OnPropertyChanged(nameof(Theta1));
            OnPropertyChanged(nameof(Theta2));
        }

        private void UpdateTargetKinematicsPreview()
        {
            var kinematic = Robot?.Kinematic;
            if (kinematic == null ||
                !kinematic.InverseKinematics(new[] { TargetX, TargetZ }, out double[] joints))
            {
                TargetTheta1 = 0.0;
                TargetTheta2 = 0.0;
                return;
            }

            TargetTheta1 = joints.Length > 0 ? joints[0] : 0.0;
            TargetTheta2 = joints.Length > 1 ? joints[1] : 0.0;
        }

        private void MoveRobot(string moveName, Func<IRobotMotion, double[], double, bool> move)
        {
            var robot = Robot;
            if (!CanMove(robot)) return;

            double targetX = TargetX;
            double targetZ = TargetZ;
            if (MessageBoxEx.ShowDialog($"Move {moveName} to X={targetX:F3}, Z={targetZ:F3}?") != true) return;

            Task.Run(() =>
            {
                try { move(robot!, new[] { targetX, targetZ }, 100.0); }
                catch { }
            });
        }

        private void MoveCircular()
        {
            var robot = Robot;
            if (!CanMove(robot)) return;

            double targetX = TargetX;
            double targetZ = TargetZ;
            double arcHeight = ArcHeight;
            if (MessageBoxEx.ShowDialog(
                    $"Move Circular to X={targetX:F3}, Z={targetZ:F3}, Arc={arcHeight:F1} mm?") != true)
            {
                return;
            }

            Task.Run(() =>
            {
                try { robot!.MoveCircular(new[] { targetX, targetZ }, arcHeight, 100.0); }
                catch { }
            });
        }

        private static bool CanMove(IRobotMotion? robot)
        {
            if (robot == null) return false;
            if (robot.Status.IsServoOn) return true;

            MessageBoxEx.ShowDialog("Servo is OFF. Please turn on Servo first.");
            return false;
        }
    }
}
