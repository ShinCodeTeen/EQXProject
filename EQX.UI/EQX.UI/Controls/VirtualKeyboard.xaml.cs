using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EQX.UI.Controls
{
    public partial class VirtualKeyboard : Window
    {
        public string InputText { get; set; } = string.Empty;
        public bool IsPasswordMode { get; }

        private bool _touchHandled;
        private bool _isShift;
        private bool _isCaps;

        private static readonly Dictionary<string, string> ShiftMap = new()
        {
            ["`"] = "~",
            ["1"] = "!",
            ["2"] = "@",
            ["3"] = "#",
            ["4"] = "$",
            ["5"] = "%",
            ["6"] = "^",
            ["7"] = "&",
            ["8"] = "*",
            ["9"] = "(",
            ["0"] = ")",
            ["-"] = "_",
            ["="] = "+",
            ["["] = "{",
            ["]"] = "}",
            ["\\"] = "|",
            [";"] = ":",
            ["'"] = "\"",
            [","] = "<",
            ["."] = ">",
            ["/"] = "?",
        };

        private string CurrentInput
        {
            get => IsPasswordMode ? passwordBox.Password : inputTextBox.Text;
            set
            {
                if (IsPasswordMode)
                {
                    passwordBox.Password = value;
                }
                else
                {
                    inputTextBox.Text = value;
                }
            }
        }

        public VirtualKeyboard(bool isPasswordMode = true)
        {
            IsPasswordMode = isPasswordMode;
            InitializeComponent();
            ApplyInputMode();
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            CurrentInput = InputText;
            UpdateKeyLabels();

            if (IsPasswordMode)
            {
                passwordBox.Focus();
            }
            else
            {
                inputTextBox.Focus();
                inputTextBox.CaretIndex = inputTextBox.Text.Length;
            }
        }

        private void ApplyInputMode()
        {
            passwordBox.Visibility = IsPasswordMode ? Visibility.Visible : Visibility.Collapsed;
            inputTextBox.Visibility = IsPasswordMode ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn)
            {
                return;
            }

            if (_touchHandled)
            {
                _touchHandled = false;
                e.Handled = true;
                return;
            }

            CurrentInput += btn.Content?.ToString();
            e.Handled = true;
        }

        private void Button_TouchUp(object sender, TouchEventArgs e)
        {
            if (sender is not Button btn)
            {
                return;
            }

            _touchHandled = true;
            CurrentInput += btn.Content?.ToString();
            e.Handled = true;
        }

        private void ShiftButton_Click(object sender, RoutedEventArgs e)
        {
            if (_touchHandled)
            {
                _touchHandled = false;
                e.Handled = true;
                return;
            }

            ToggleShift();
            e.Handled = true;
        }

        private void ShiftButton_TouchUp(object sender, TouchEventArgs e)
        {
            _touchHandled = true;
            ToggleShift();
            e.Handled = true;
        }

        private void CapsLockButton_Click(object sender, RoutedEventArgs e)
        {
            if (_touchHandled)
            {
                _touchHandled = false;
                e.Handled = true;
                return;
            }

            ToggleCapsLock();
            e.Handled = true;
        }

        private void CapsLockButton_TouchUp(object sender, TouchEventArgs e)
        {
            _touchHandled = true;
            ToggleCapsLock();
            e.Handled = true;
        }

        private void ToggleShift()
        {
            _isShift = !_isShift;
            UpdateKeyLabels();
        }

        private void ToggleCapsLock()
        {
            _isCaps = !_isCaps;
            UpdateKeyLabels();
        }

        private void UpdateKeyLabels()
        {
            var characterStyle = (Style)KeyboardPanel.Resources["CharacterButton"];
            foreach (Button btn in KeysGrid.Children.OfType<Button>())
            {
                if (btn.Style != characterStyle)
                {
                    continue;
                }

                string original = btn.Tag as string ?? btn.Content?.ToString() ?? string.Empty;
                if (original.Length == 1 && char.IsLetter(original[0]))
                {
                    original = original.ToLowerInvariant();
                }

                btn.Tag = original;
                btn.Content = ToKeyLabel(original);
            }

            SetToggleLook(ShiftLeftButton, _isShift);
            SetToggleLook(ShiftRightButton, _isShift);
            SetToggleLook(CapsLockButton, _isCaps);
        }

        private static void SetToggleLook(Button button, bool isOn)
        {
            button.Background = isOn ? new SolidColorBrush(Color.FromRgb(0xCC, 0xE4, 0xF7)) : Brushes.White;
            button.BorderBrush = isOn ? new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD7)) : new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));
        }

        private string ToKeyLabel(string original)
        {
            if (original.Length != 1)
            {
                return original;
            }

            if (char.IsLetter(original[0]))
            {
                bool upper = _isShift ^ _isCaps;
                return upper ? original.ToUpperInvariant() : original.ToLowerInvariant();
            }

            return _isShift && ShiftMap.TryGetValue(original, out string? shifted)
                ? shifted
                : original;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            if (_touchHandled)
            {
                _touchHandled = false;
                e.Handled = true;
                return;
            }

            DialogResult = false;
            e.Handled = true;
        }

        private void EnterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_touchHandled)
            {
                _touchHandled = false;
                e.Handled = true;
                return;
            }

            DialogResult = true;
            InputText = CurrentInput;
            e.Handled = true;
        }

        private void BackspaceButton_Click(object sender, RoutedEventArgs e)
        {
            if (_touchHandled)
            {
                _touchHandled = false;
                e.Handled = true;
                return;
            }

            if (CurrentInput.Length <= 0)
            {
                return;
            }

            CurrentInput = CurrentInput[..^1];
            e.Handled = true;
        }

        private void CloseButton_TouchUp(object sender, TouchEventArgs e)
        {
            _touchHandled = true;
            DialogResult = false;
            e.Handled = true;
        }

        private void EnterButton_TouchUp(object sender, TouchEventArgs e)
        {
            _touchHandled = true;
            DialogResult = true;
            InputText = CurrentInput;
            e.Handled = true;
        }

        private void BackspaceButtonTouchUp(object sender, TouchEventArgs e)
        {
            _touchHandled = true;
            if (CurrentInput.Length <= 0)
            {
                return;
            }

            CurrentInput = CurrentInput[..^1];
            e.Handled = true;
        }
    }
}
