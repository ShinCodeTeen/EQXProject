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
    public partial class RobotUVWView : UserControl
    {
        private readonly IReadOnlyList<double> _jogSpeedRates = new[] { 0.05, 0.2, 0.5, 1.0 };
        private readonly IReadOnlyList<double> _incrementDistances = new[] { 0.1, 0.5, 1.0, 5.0, 10.0 };
        private DispatcherTimer? _positionTimer;
        private bool _updatingTargetText;

        public static readonly DependencyProperty RobotProperty =
            DependencyProperty.Register(
                nameof(Robot),
                typeof(IRobotMotion),
                typeof(RobotUVWView),
                new PropertyMetadata(null));

        public static readonly DependencyProperty MaxJogSpeedProperty =
            DependencyProperty.Register(
                nameof(MaxJogSpeed),
                typeof(double),
                typeof(RobotUVWView),
                new PropertyMetadata(100.0));

        public static readonly DependencyProperty TargetXProperty =
            DependencyProperty.Register(
                nameof(TargetX),
                typeof(double),
                typeof(RobotUVWView),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTargetXChanged));

        public static readonly DependencyProperty TargetYProperty =
            DependencyProperty.Register(
                nameof(TargetY),
                typeof(double),
                typeof(RobotUVWView),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTargetYChanged));

        public static readonly DependencyProperty TargetRzProperty =
            DependencyProperty.Register(
                nameof(TargetRz),
                typeof(double),
                typeof(RobotUVWView),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTargetRzChanged));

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

        public double TargetX
        {
            get => (double)GetValue(TargetXProperty);
            set => SetValue(TargetXProperty, value);
        }

        public double TargetY
        {
            get => (double)GetValue(TargetYProperty);
            set => SetValue(TargetYProperty, value);
        }

        public double TargetRz
        {
            get => (double)GetValue(TargetRzProperty);
            set => SetValue(TargetRzProperty, value);
        }

        private static void OnTargetXChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RobotUVWView view && e.NewValue is double val)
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

        private static void OnTargetYChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RobotUVWView view && e.NewValue is double val)
            {
                if (view.TxtTargetY != null && (!double.TryParse(view.TxtTargetY.Text, out double cur) || Math.Abs(cur - val) > 0.0001))
                {
                    view._updatingTargetText = true;
                    try { view.TxtTargetY.Text = val.ToString("F3"); }
                    finally { view._updatingTargetText = false; }
                }
                view.UpdateTargetKinematicsPreview();
            }
        }

        private static void OnTargetRzChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RobotUVWView view && e.NewValue is double val)
            {
                if (view.TxtTargetRz != null && (!double.TryParse(view.TxtTargetRz.Text, out double cur) || Math.Abs(cur - val) > 0.0001))
                {
                    view._updatingTargetText = true;
                    try { view.TxtTargetRz.Text = val.ToString("F3"); }
                    finally { view._updatingTargetText = false; }
                }
                view.UpdateTargetKinematicsPreview();
            }
        }

        public RobotUVWView()
        {
            InitializeComponent();
            Loaded += RobotUVWView_Loaded;
            Unloaded += RobotUVWView_Unloaded;

            UpdateJogValueItems();
            UpdateNavigationPadLabels();
        }

        private void RobotUVWView_Loaded(object sender, RoutedEventArgs e)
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

        private void RobotUVWView_Unloaded(object sender, RoutedEventArgs e)
        {
            _positionTimer?.Stop();
        }

        private void PositionTimer_Tick(object? sender, EventArgs e)
        {
            var robot = ActiveRobot;
            if (robot?.Status == null) return;

            var cartesian = robot.Status.CurrentCartesianPosition;
            if (cartesian != null && cartesian.Length >= 3)
            {
                if (TxtCurrentX != null) TxtCurrentX.Text = cartesian[0].ToString("F3");
                if (TxtCurrentY != null) TxtCurrentY.Text = cartesian[1].ToString("F3");
                if (TxtCurrentRz != null) TxtCurrentRz.Text = cartesian[2].ToString("F3");
            }

            var joints = robot.Status.CurrentJointPosition;
            if (joints != null && joints.Length >= 3)
            {
                if (TxtCurrentU != null) TxtCurrentU.Text = joints[0].ToString("F3");
                if (TxtCurrentV != null) TxtCurrentV.Text = joints[1].ToString("F3");
                if (TxtCurrentW != null) TxtCurrentW.Text = joints[2].ToString("F3");
            }
        }

        private IRobotMotion? ActiveRobot => Robot ?? DataContext as IRobotMotion;

        private bool IsJogMode => JogMode.IsChecked == true;

        private bool IsCartesianMode => BtnCoordMode.IsChecked == true;

        private void JogMode_Click(object sender, RoutedEventArgs e)
        {
            UpdateJogValueItems();
        }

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
            }
            else
            {
                CboJogValue.ItemsSource = new[] { "0.1 mm", "0.5 mm", "1.0 mm", "5.0 mm", "10.0 mm" };
                CboJogValue.SelectedIndex = 2;
            }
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
            return 30.0;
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
            if (CboJogValue.SelectedItem is double d) return d;
            if (CboJogValue.SelectedItem is int i) return (double)i;
            int index = Math.Clamp(CboJogValue.SelectedIndex, 0, _incrementDistances.Count - 1);
            return _incrementDistances[index];
        }

        private void BtnCoordMode_Click(object sender, RoutedEventArgs e)
        {
            UpdateNavigationPadLabels();
        }

        private void UpdateNavigationPadLabels()
        {
            if (IsCartesianMode)
            {
                BtnTopLeft.Content = "Rz-";
                BtnTopLeft.Tag = "Rz-";
                BtnTopLeft.Image = (ImageSource)FindResource("image_turn_left_selected");
                BtnTopLeft.DisabledImage = (ImageSource)FindResource("image_turn_left_normal_light");

                BtnTopMid.Content = "Y+";
                BtnTopMid.Tag = "Y+";
                BtnTopMid.Image = (ImageSource)FindResource("image_up_selected");
                BtnTopMid.DisabledImage = (ImageSource)FindResource("image_up_normal_light");

                BtnTopRight.Content = "Rz+";
                BtnTopRight.Tag = "Rz+";
                BtnTopRight.Image = (ImageSource)FindResource("image_turn_right_selected");
                BtnTopRight.DisabledImage = (ImageSource)FindResource("image_turn_right_normal_light");

                BtnMidLeft.Content = "X-";
                BtnMidLeft.Tag = "X-";
                BtnMidLeft.Image = (ImageSource)FindResource("image_left_selected");
                BtnMidLeft.DisabledImage = (ImageSource)FindResource("image_left_normal_light");

                BtnMidRight.Content = "X+";
                BtnMidRight.Tag = "X+";
                BtnMidRight.Image = (ImageSource)FindResource("image_right_selected");
                BtnMidRight.DisabledImage = (ImageSource)FindResource("image_right_normal_light");

                BtnBotMid.Content = "Y-";
                BtnBotMid.Tag = "Y-";
                BtnBotMid.Image = (ImageSource)FindResource("image_down_selected");
                BtnBotMid.DisabledImage = (ImageSource)FindResource("image_down_normal_light");
            }
            else
            {
                BtnTopLeft.Content = "U-";
                BtnTopLeft.Tag = "U-";
                BtnTopLeft.Image = (ImageSource)FindResource("image_left_selected");
                BtnTopLeft.DisabledImage = (ImageSource)FindResource("image_left_normal_light");

                BtnTopMid.Content = "V+";
                BtnTopMid.Tag = "V+";
                BtnTopMid.Image = (ImageSource)FindResource("image_up_selected");
                BtnTopMid.DisabledImage = (ImageSource)FindResource("image_up_normal_light");

                BtnTopRight.Content = "U+";
                BtnTopRight.Tag = "U+";
                BtnTopRight.Image = (ImageSource)FindResource("image_right_selected");
                BtnTopRight.DisabledImage = (ImageSource)FindResource("image_right_normal_light");

                BtnMidLeft.Content = "W-";
                BtnMidLeft.Tag = "W-";
                BtnMidLeft.Image = (ImageSource)FindResource("image_left_selected");
                BtnMidLeft.DisabledImage = (ImageSource)FindResource("image_left_normal_light");

                BtnMidRight.Content = "W+";
                BtnMidRight.Tag = "W+";
                BtnMidRight.Image = (ImageSource)FindResource("image_right_selected");
                BtnMidRight.DisabledImage = (ImageSource)FindResource("image_right_normal_light");

                BtnBotMid.Content = "V-";
                BtnBotMid.Tag = "V-";
                BtnBotMid.Image = (ImageSource)FindResource("image_down_selected");
                BtnBotMid.DisabledImage = (ImageSource)FindResource("image_down_normal_light");
            }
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
            int index = textBox == TxtTargetX ? 0 : textBox == TxtTargetY ? 1 : 2;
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
        }

        private bool TryGetTarget(out double x, out double y, out double rz, bool focusInvalid = false)
        {
            bool validX = TryParseTarget(TxtTargetX.Text, out x);
            bool validY = TryParseTarget(TxtTargetY.Text, out y);
            bool validRz = TryParseTarget(TxtTargetRz.Text, out rz);
            foreach (var (textBox, valid, axis) in new[]
                { (TxtTargetX, validX, "X"), (TxtTargetY, validY, "Y"), (TxtTargetRz, validRz, "Rz") })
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
            if (focusInvalid && (!validX || !validY || !validRz))
            {
                var invalid = !validX ? TxtTargetX : !validY ? TxtTargetY : TxtTargetRz;
                invalid.Focus();
                invalid.SelectAll();
            }
            return validX && validY && validRz;
        }

        private void TxtTarget_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsInitialized || _updatingTargetText) return;
            if (sender == TxtTargetX && TryParseTarget(TxtTargetX.Text, out double tx))
            {
                if (Math.Abs(TargetX - tx) > 0.0001) SetCurrentValue(TargetXProperty, tx);
            }
            else if (sender == TxtTargetY && TryParseTarget(TxtTargetY.Text, out double ty))
            {
                if (Math.Abs(TargetY - ty) > 0.0001) SetCurrentValue(TargetYProperty, ty);
            }
            else if (sender == TxtTargetRz && TryParseTarget(TxtTargetRz.Text, out double trz))
            {
                if (Math.Abs(TargetRz - trz) > 0.0001) SetCurrentValue(TargetRzProperty, trz);
            }
            UpdateTargetKinematicsPreview();
        }

        private void UpdateTargetKinematicsPreview()
        {
            if (TxtTargetX == null || TxtTargetY == null || TxtTargetRz == null ||
                TxtTargetU == null || TxtTargetV == null || TxtTargetW == null)
            {
                return;
            }

            if (!TryGetTarget(out double tx, out double ty, out double trz))
            {
                TxtTargetU.Text = "—";
                TxtTargetV.Text = "—";
                TxtTargetW.Text = "—";
                return;
            }
            var kinematic = ActiveRobot?.Kinematic;

            if (kinematic == null ||
                !kinematic.InverseKinematics(new[] { tx, ty, trz }, out double[] joints))
            {
                TxtTargetU.Text = "0.000";
                TxtTargetV.Text = "0.000";
                TxtTargetW.Text = "0.000";
                TxtTargetX.Foreground = Brushes.Red;
                TxtTargetY.Foreground = Brushes.Red;
                TxtTargetRz.Foreground = Brushes.Red;
                return;
            }

            TxtTargetX.ClearValue(ForegroundProperty);
            TxtTargetY.ClearValue(ForegroundProperty);
            TxtTargetRz.ClearValue(ForegroundProperty);

            TxtTargetU.Text = (joints.Length > 0 ? joints[0] : 0.0).ToString("F3");
            TxtTargetV.Text = (joints.Length > 1 ? joints[1] : 0.0).ToString("F3");
            TxtTargetW.Text = (joints.Length > 2 ? joints[2] : 0.0).ToString("F3");
        }

        private void ButtonMovePtp_Click(object sender, RoutedEventArgs e)
        {
            var robot = ActiveRobot;
            if (robot == null) return;

            if (!TryGetTarget(out double tx, out double ty, out double trz, true)) return;
            if (MessageBoxEx.ShowDialog(
                    string.Format(GetResourceText("str_ConfirmMoveUvwPtp", "Move PTP to X={0:F3}, Y={1:F3}, Rz={2:F3}°?"), tx, ty, trz),
                    caption: GetResourceText("str_Confirm", "Confirm")) != true) return;

            double vel = GetMoveVelocity();
            Task.Run(() =>
            {
                try
                {
                    robot.MovePtp(new[] { tx, ty, trz }, vel);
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

            if (!IsCartesianMode)
            {
                int axisIndex = -1;
                if (direction.StartsWith("U", StringComparison.Ordinal)) axisIndex = 0;
                else if (direction.StartsWith("V", StringComparison.Ordinal)) axisIndex = 1;
                else if (direction.StartsWith("W", StringComparison.Ordinal)) axisIndex = 2;

                if (axisIndex >= 0)
                {
                    StartJointMove(robot, axisIndex, isPositive);
                }
                return;
            }

            ECoordinate coordinate;
            if (direction.StartsWith("X", StringComparison.Ordinal))
                coordinate = ECoordinate.X;
            else if (direction.StartsWith("Y", StringComparison.Ordinal))
                coordinate = ECoordinate.Y;
            else
                coordinate = ECoordinate.Rz;

            StartCartesianMove(robot, coordinate, isPositive);
        }

        private void StartJointMove(IRobotMotion robot, int axisIndex, bool isPositive)
        {
            if (IsJogMode)
            {
                double velocity = GetJogVelocity();
                Task.Run(() =>
                {
                    try { robot.MoveJogJoint(axisIndex, isPositive, velocity); }
                    catch { }
                });
                return;
            }

            double[]? joints = robot.Status.CurrentJointPosition;
            if (joints == null || joints.Length < 3) return;

            double distance = GetIncrementDistance() * (isPositive ? 1.0 : -1.0);
            double[] targetJoints = (double[])joints.Clone();
            targetJoints[axisIndex] += distance;

            double incVel = GetMoveVelocity();
            Task.Run(() =>
            {
                try
                {
                    if (robot.Kinematic.ForwardKinematics(targetJoints, out double[] targetCartesian))
                    {
                        robot.MovePtp(targetCartesian, incVel);
                    }
                }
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
            if (current == null || current.Length < 3) return;

            double distance = GetIncrementDistance() * (isPositive ? 1.0 : -1.0);
            double targetX = current[0] + (coordinate == ECoordinate.X ? distance : 0.0);
            double targetY = current[1] + (coordinate == ECoordinate.Y ? distance : 0.0);
            double targetRz = current[2] + (coordinate == ECoordinate.Rz ? distance : 0.0);

            double incVel = GetMoveVelocity();
            Task.Run(() =>
            {
                try
                {
                    robot.MovePtp(new[] { targetX, targetY, targetRz }, incVel);
                }
                catch { }
            });
        }

        private void BtnJog_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (IsJogMode) StopRobot();
        }

        private void BtnJog_MouseLeave(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            if (IsJogMode) StopRobot();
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
