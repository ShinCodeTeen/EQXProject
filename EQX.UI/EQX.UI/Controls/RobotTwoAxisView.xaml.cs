using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using EQX.Core.Motion;
using EQX.Core.Recipe;
using EQX.Core.Robot;

namespace EQX.UI.Controls
{
    public partial class RobotTwoAxisView : UserControl
    {
        private readonly IReadOnlyList<double> _jogSpeedRates = new[] { 0.05, 0.2, 0.5, 1.0 };
        private readonly IReadOnlyList<double> _incrementDistances = new[] { 0.5, 1.0, 5.0, 10.0 };
        private DispatcherTimer? _positionTimer;
        private bool _updatingTargetText;

        public static readonly DependencyProperty RobotProperty =
            DependencyProperty.Register(
                nameof(Robot),
                typeof(IRobotMotion),
                typeof(RobotTwoAxisView),
                new PropertyMetadata(null));

        public static readonly DependencyProperty MaxJogSpeedProperty =
            DependencyProperty.Register(
                nameof(MaxJogSpeed),
                typeof(double),
                typeof(RobotTwoAxisView),
                new PropertyMetadata(100.0));

        public static readonly DependencyProperty ArcHeightProperty =
            DependencyProperty.Register(
                nameof(ArcHeight),
                typeof(double),
                typeof(RobotTwoAxisView),
                new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnArcHeightChanged));

        public static readonly DependencyProperty TargetXProperty =
            DependencyProperty.Register(
                nameof(TargetX),
                typeof(double),
                typeof(RobotTwoAxisView),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTargetXChanged));

        public static readonly DependencyProperty TargetZProperty =
            DependencyProperty.Register(
                nameof(TargetZ),
                typeof(double),
                typeof(RobotTwoAxisView),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTargetZChanged));

        public IRobotMotion? Robot
        {
            get => (IRobotMotion?)GetValue(RobotProperty);
            set => SetValue(RobotProperty, value);
        }

        public double MaxJogSpeed
        {
            get => (double)GetValue(MaxJogSpeedProperty);
            set => SetValue(MaxJogSpeedProperty, value);
        }

        public double ArcHeight
        {
            get => (double)GetValue(ArcHeightProperty);
            set => SetValue(ArcHeightProperty, value);
        }

        public double TargetX
        {
            get => (double)GetValue(TargetXProperty);
            set => SetValue(TargetXProperty, value);
        }

        public double TargetZ
        {
            get => (double)GetValue(TargetZProperty);
            set => SetValue(TargetZProperty, value);
        }

        private static void OnTargetXChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RobotTwoAxisView view && e.NewValue is double val)
            {
                if (view.TxtTargetX != null && (!double.TryParse(view.TxtTargetX.Text, out double cur) || Math.Abs(cur - val) > 0.0001))
                {
                    view._updatingTargetText = true;
                    try { view.TxtTargetX.Text = val.ToString("F3"); }
                    finally { view._updatingTargetText = false; }
                }
                view.UpdateTargetKinematicsPreview();
            }
        }

        private static void OnTargetZChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RobotTwoAxisView view && e.NewValue is double val)
            {
                if (view.TxtTargetZ != null && (!double.TryParse(view.TxtTargetZ.Text, out double cur) || Math.Abs(cur - val) > 0.0001))
                {
                    view._updatingTargetText = true;
                    try { view.TxtTargetZ.Text = val.ToString("F3"); }
                    finally { view._updatingTargetText = false; }
                }
                view.UpdateTargetKinematicsPreview();
            }
        }

        private static void OnArcHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RobotTwoAxisView view && e.NewValue is double val)
            {
                if (view.TxtArcHeight != null && (!double.TryParse(view.TxtArcHeight.Text, out double current) || Math.Abs(current - val) > 0.001))
                {
                    view.TxtArcHeight.Text = val.ToString("F1");
                }
            }
        }

        public RobotTwoAxisView()
        {
            InitializeComponent();
            Loaded += RobotTwoAxisView_Loaded;
            Unloaded += RobotTwoAxisView_Unloaded;

            CboJogMode.ItemsSource = new[] { "JOG", "INC" };
            CboJogMode.SelectedIndex = 0;
            CboJogMode.SelectionChanged += CboJogMode_SelectionChanged;
            UpdateJogValueItems();

            if (TxtArcHeight != null)
            {
                TxtArcHeight.Text = ArcHeight.ToString("F1");
            }
        }

        private void RobotTwoAxisView_Loaded(object sender, RoutedEventArgs e)
        {
            if (_positionTimer == null)
            {
                _positionTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(50)
                };
                _positionTimer.Tick += PositionTimer_Tick;
            }
            _positionTimer.Start();
            UpdateTargetKinematicsPreview();
        }

        private void RobotTwoAxisView_Unloaded(object sender, RoutedEventArgs e)
        {
            _positionTimer?.Stop();
        }

        private void PositionTimer_Tick(object? sender, EventArgs e)
        {
            var robot = ActiveRobot;
            if (robot?.Status == null) return;

            var cartesian = robot.Status.CurrentCartesianPosition;
            if (cartesian != null && cartesian.Length >= 2)
            {
                if (TxtCurrentX != null) TxtCurrentX.Text = cartesian[0].ToString("F3");
                if (TxtCurrentZ != null) TxtCurrentZ.Text = cartesian[1].ToString("F3");
            }

            var joints = robot.Status.CurrentJointPosition;
            if (joints != null && joints.Length >= 2)
            {
                if (TxtTheta1 != null) TxtTheta1.Text = joints[0].ToString("F3");
                if (TxtTheta2 != null) TxtTheta2.Text = joints[1].ToString("F3");
            }
        }

        private IRobotMotion? ActiveRobot => Robot ?? DataContext as IRobotMotion;

        private bool IsJogMode => CboJogMode.SelectedIndex <= 0;

        private void UpdateJogValueItems()
        {
            if (IsJogMode)
            {
                CboJogValue.ItemsSource = new[]
                {
                    GetResourceText("str_SuperSlow", "Super Slow"),
                    GetResourceText("str_Slow", "Slow"),
                    GetResourceText("str_Medium", "Medium"),
                    GetResourceText("str_High", "High")
                };
                CboJogValue.SelectedIndex = 1;
                return;
            }

            CboJogValue.ItemsSource = new[] { "0.1 mm", "0.5 mm", "1.0 mm", "5.0 mm", "10.0 mm" };
            CboJogValue.SelectedIndex = 2;
        }

        private static string GetResourceText(string key, string fallback)
        {
            return Application.Current?.TryFindResource(key) as string ?? fallback;
        }

        private double GetJogVelocity()
        {
            int index = Math.Clamp(CboJogValue.SelectedIndex, 0, _jogSpeedRates.Count - 1);
            double rate = _jogSpeedRates[index];
            double maxSpeed = MaxJogSpeed;
            var robot = ActiveRobot;
            if (robot?.Axes != null && robot.Axes.Count > 0 && robot.Axes[0].Parameter != null)
            {
                maxSpeed = Math.Min(maxSpeed, robot.Axes[0].Parameter.MaxVelocity);
            }
            return rate * maxSpeed;
        }

        private double GetMoveVelocity()
        {
            var robot = ActiveRobot;
            if (robot?.Axes != null && robot.Axes.Count > 0 && robot.Axes[0].Parameter != null && robot.Axes[0].Parameter.Velocity > 0)
            {
                return robot.Axes[0].Parameter.Velocity;
            }
            return 50.0;
        }

        private double GetIncrementDistance()
        {
            if (CboJogValue.SelectedItem is string item)
            {
                string numStr = item.Replace("mm", "", StringComparison.OrdinalIgnoreCase).Trim();
                if (double.TryParse(numStr, out double val))
                {
                    return val;
                }
            }
            int index = Math.Clamp(CboJogValue.SelectedIndex, 0, _incrementDistances.Count - 1);
            return _incrementDistances[index];
        }

        private void CboJogMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateJogValueItems();
        }

        private bool ValidateAndUpdateArcHeight()
        {
            if (TxtArcHeight == null) return false;
            if (!TryParseTarget(TxtArcHeight.Text, out double val))
            {
                TxtArcHeight.BorderBrush = Brushes.Red;
                TxtArcHeight.ToolTip = "Curve: 10–30 mm";
                return false;
            }
            val = Math.Clamp(val, 10.0, 30.0);
            TxtArcHeight.ClearValue(BorderBrushProperty);
            TxtArcHeight.ClearValue(ToolTipProperty);
            ArcHeight = val;
            TxtArcHeight.Text = val.ToString("F1");
            return true;
        }

        private static bool TryParseTarget(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture, out value) && double.IsFinite(value);
        }

        private void NumericValue_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            EditNumericValue((TextBox)sender);
        }

        private void NumericValue_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter && e.Key != Key.Space && e.Key != Key.F2) return;
            e.Handled = true;
            if (!e.IsRepeat) EditNumericValue((TextBox)sender);
        }

        private void EditNumericValue(TextBox textBox)
        {
            if (!TryParseTarget(textBox.Text, out double currentValue)) return;
            SingleRecipeMinMaxAttribute? limits = null;
            if (textBox == TxtArcHeight)
            {
                limits = new SingleRecipeMinMaxAttribute { Min = 10.0, Max = 30.0 };
            }
            else
            {
                int index = textBox == TxtTargetX ? 0 : 1;
                var parameter = ActiveRobot?.Parameter;
                if (parameter?.MinCartesianLimits?.Length > index && parameter.MaxCartesianLimits?.Length > index
                    && double.IsFinite(parameter.MinCartesianLimits[index])
                    && double.IsFinite(parameter.MaxCartesianLimits[index])
                    && parameter.MinCartesianLimits[index] <= parameter.MaxCartesianLimits[index])
                {
                    limits = new SingleRecipeMinMaxAttribute
                    {
                        Min = parameter.MinCartesianLimits[index],
                        Max = parameter.MaxCartesianLimits[index]
                    };
                }
            }
            var editor = new DataEditor(currentValue, limits!)
            {
                Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Number1 = currentValue
            };
            if (editor.ShowDialog() != true) return;
            if (!double.IsFinite(editor.NewValue))
            {
                MessageBoxEx.ShowDialog(
                    GetResourceText("str_WrongInputFormat", "Enter a valid finite number."),
                    confirmRequest: false, caption: GetResourceText("str_Confirm", "Confirm"));
                return;
            }
            textBox.Text = editor.NewValue.ToString("F3", CultureInfo.CurrentCulture);
            if (textBox == TxtArcHeight) ValidateAndUpdateArcHeight();
        }

        private bool TryGetTarget(out double x, out double z, bool focusInvalid = false)
        {
            bool validX = TryParseTarget(TxtTargetX.Text, out x);
            bool validZ = TryParseTarget(TxtTargetZ.Text, out z);
            foreach (var (textBox, valid, axis) in new[] { (TxtTargetX, validX, "X"), (TxtTargetZ, validZ, "Z") })
            {
                if (valid)
                {
                    textBox.ClearValue(BorderBrushProperty);
                    textBox.ClearValue(ToolTipProperty);
                }
                else
                {
                    textBox.BorderBrush = Brushes.Red;
                    textBox.ToolTip = $"Target {axis}: -123{CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator}456";
                }
            }
            if (focusInvalid && (!validX || !validZ))
            {
                var invalid = !validX ? TxtTargetX : TxtTargetZ;
                invalid.Focus();
                invalid.SelectAll();
            }
            return validX && validZ;
        }

        private void TxtTarget_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsInitialized || _updatingTargetText) return;
            if (sender == TxtTargetX && TryParseTarget(TxtTargetX.Text, out double tx))
            {
                if (Math.Abs(TargetX - tx) > 0.0001)
                {
                    SetCurrentValue(TargetXProperty, tx);
                }
            }
            else if (sender == TxtTargetZ && TryParseTarget(TxtTargetZ.Text, out double tz))
            {
                if (Math.Abs(TargetZ - tz) > 0.0001)
                {
                    SetCurrentValue(TargetZProperty, tz);
                }
            }
            UpdateTargetKinematicsPreview();
        }

        private void UpdateTargetKinematicsPreview()
        {
            if (TxtTargetX == null || TxtTargetZ == null || TxtTargetTheta1 == null || TxtTargetTheta2 == null)
            {
                return;
            }

            if (!TryGetTarget(out double tx, out double tz))
            {
                TxtTargetTheta1.Text = "—";
                TxtTargetTheta2.Text = "—";
                return;
            }
            var kinematic = ActiveRobot?.Kinematic;
            if (kinematic == null ||
                !kinematic.InverseKinematics(new[] { tx, tz }, out double[] joints))
            {
                TxtTargetTheta1.Text = "0.000";
                TxtTargetTheta2.Text = "0.000";
                return;
            }

            TxtTargetTheta1.Text = (joints.Length > 0 ? joints[0] : 0.0).ToString("F3");
            TxtTargetTheta2.Text = (joints.Length > 1 ? joints[1] : 0.0).ToString("F3");
        }

        private void ButtonMovePtp_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;

            if (!TryGetTarget(out double tx, out double tz, true)) return;
            if (MessageBoxEx.ShowDialog(
                    string.Format(GetResourceText("str_ConfirmMovePtp", "Move PTP to X={0:F3}, Z={1:F3}?"), tx, tz),
                    caption: GetResourceText("str_Confirm", "Confirm")) != true) return;

            double vel = GetMoveVelocity();
            Task.Run(() =>
            {
                try
                {
                    robot.MovePtp(new[] { tx, tz }, vel);
                }
                catch { }
            });
        }

        private void ButtonMoveLinear_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;

            if (!TryGetTarget(out double tx, out double tz, true)) return;
            if (MessageBoxEx.ShowDialog(
                    string.Format(GetResourceText("str_ConfirmMoveLinear", "Move Linear to X={0:F3}, Z={1:F3}?"), tx, tz),
                    caption: GetResourceText("str_Confirm", "Confirm")) != true) return;

            double vel = GetMoveVelocity();
            Task.Run(() =>
            {
                try
                {
                    robot.MoveLinear(new[] { tx, tz }, vel);
                }
                catch { }
            });
        }

        private void ButtonMoveCir_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;

            if (!TryGetTarget(out double tx, out double tz, true)) return;
            if (!ValidateAndUpdateArcHeight())
            {
                TxtArcHeight.Focus();
                TxtArcHeight.SelectAll();
                return;
            }
            double arc = ArcHeight;
            if (MessageBoxEx.ShowDialog(
                    string.Format(GetResourceText("str_ConfirmMoveCircular", "Move Circular to X={0:F3}, Z={1:F3}, Arc={2:F1} mm?"), tx, tz, arc),
                    caption: GetResourceText("str_Confirm", "Confirm")) != true) return;

            double vel = GetMoveVelocity();
            Task.Run(() =>
            {
                try
                {
                    robot.MoveCircular(new[] { tx, tz }, arc, vel);
                }
                catch { }
            });
        }

        private async void ButtonServoOn_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;

            if (!robot.Status.IsServoOn && robot.Status.IsAlarm)
            {
                MessageBoxEx.ShowDialog(
                    GetResourceText("str_PleaseResetAlarmBeforeServo", "Please reset the Alarm before turning on Servo."),
                    caption: GetResourceText("str_Confirm", "Confirm"));
                return;
            }

            var btn = sender as Button;
            if (btn != null) btn.IsEnabled = false;

            try
            {
                await Task.Run(() =>
                {
                    if (robot.Status.IsServoOn)
                        robot.MotionOff();
                    else
                        robot.MotionOn();
                });
            }
            finally
            {
                if (btn != null) btn.IsEnabled = true;
            }
        }

        private void ButtonHome_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;
            string message = (string)Application.Current.Resources["str_MoveRobotToSafePositionBeforeHome"];
            string caption = (string)Application.Current.Resources["str_Confirm"];
            if (MessageBoxEx.ShowDialog(message, caption) != true)
            {
                return;
            }
            Task.Run(() =>
            {
                try { robot.SearchOrigin(); }
                catch { }
            });
        }

        private void ButtonStop_Click(object sender, RoutedEventArgs e)
        {
            StopRobot();
        }

        private void ButtonAlarmReset_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;
            Task.Run(() =>
            {
                try
                {
                    robot.AlarmReset();
                    foreach (var axis in robot.Axes)
                    {
                        axis.AlarmReset();
                    }
                }
                catch { }
            });
        }

        private void BtnJog_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement { Tag: string direction }) return;

            var robot = ActiveRobot;
            if (robot == null) return;

            bool isPositive = direction.EndsWith("+", StringComparison.Ordinal);

            if (direction.StartsWith("R1", StringComparison.Ordinal))
            {
                StartJointMove(robot, 0, isPositive);
                return;
            }

            if (direction.StartsWith("R2", StringComparison.Ordinal))
            {
                StartJointMove(robot, 1, isPositive);
                return;
            }

            ECoordinate coordinate = direction.StartsWith("X", StringComparison.Ordinal)
                ? ECoordinate.X
                : ECoordinate.Z;
            StartCartesianMove(robot, coordinate, isPositive);
        }

        private void StartJointMove(IRobotMotion robot, int axisIndex, bool isPositive)
        {
            double velocity = GetJogVelocity();
            Task.Run(() =>
            {
                try { robot.MoveJogJoint(axisIndex, isPositive, velocity); }
                catch { }
            });
        }

        private void StartCartesianMove(IRobotMotion robot, ECoordinate coordinate, bool isPositive)
        {
            if (IsJogMode)
            {
                double velocity = GetJogVelocity();
                Task.Run(() =>
                {
                    try { robot.MoveJogCartesian(coordinate, isPositive, velocity); }
                    catch { }
                });
                return;
            }

            double[]? current = robot.Status.CurrentCartesianPosition;
            if (current == null || current.Length < 2) return;
            double incvel = GetMoveVelocity();

            double distance = GetIncrementDistance() * (isPositive ? 1.0 : -1.0);
            double targetX = current[0] + (coordinate == ECoordinate.X ? distance : 0.0);
            double targetZ = current[1] + (coordinate == ECoordinate.Z ? distance : 0.0);

            Task.Run(() =>
            {
                try
                {
                    if (!robot.MoveLinear(new[] { targetX, targetZ }, incvel))
                    {
                        robot.MovePtp(new[] { targetX, targetZ }, incvel);
                    }
                }
                catch { }
            });
        }

        private void BtnJog_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string direction } && (direction.StartsWith("R1", StringComparison.Ordinal) || direction.StartsWith("R2", StringComparison.Ordinal)))
            {
                StopRobot();
                return;
            }

            if (IsJogMode) StopRobot();
        }

        private void BtnJog_MouseLeave(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;

            if (sender is FrameworkElement { Tag: string direction } && (direction.StartsWith("R1", StringComparison.Ordinal) || direction.StartsWith("R2", StringComparison.Ordinal)))
            {
                StopRobot();
                return;
            }

            if (IsJogMode)
            {
                StopRobot();
            }
        }

        private void StopRobot()
        {
            var robot = ActiveRobot;
            if (robot == null) return;

            Task.Run(() =>
            {
                try
                {
                    robot.Stop();
                    foreach (var axis in robot.Axes)
                    {
                        axis.Stop(true);
                    }
                }
                catch { }
            });
        }
    }
}
