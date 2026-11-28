using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace EQX.UI.Controls
{
    /// <summary>
    /// Dialog to input Recipe Id / Name (used for Copy and Rename recipe)
    /// </summary>
    public partial class CreateNewRecipeWindow : Window, INotifyPropertyChanged
    {
        private string _caption = "New Recipe";
        private string _subCaption = string.Empty;
        private string _confirmText = "Confirm";
        private string _recipeIdHint = string.Empty;
        private bool _isRecipeIdReadOnly;
        private string _recipeIdText = "0";
        private string _recipeName = string.Empty;
        private string _validationMessage = string.Empty;
        private bool _canConfirm;
        private Func<int, string, string?>? _validator;

        public CreateNewRecipeWindow()
        {
            InitializeComponent();
            this.DataContext = this;
            Validate();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Caption
        {
            get => _caption;
            set => SetField(ref _caption, value);
        }

        public string SubCaption
        {
            get => _subCaption;
            set => SetField(ref _subCaption, value);
        }

        public string ConfirmText
        {
            get => _confirmText;
            set => SetField(ref _confirmText, value);
        }

        public string RecipeIdHint
        {
            get => _recipeIdHint;
            set => SetField(ref _recipeIdHint, value);
        }

        public bool IsRecipeIdReadOnly
        {
            get => _isRecipeIdReadOnly;
            set
            {
                if (SetField(ref _isRecipeIdReadOnly, value))
                    OnPropertyChanged(nameof(IsRecipeIdEditable));
            }
        }

        public bool IsRecipeIdEditable => IsRecipeIdReadOnly == false;

        /// <summary>
        /// Extra validation (duplicate Id/Name...). Return error message, or null when valid.
        /// </summary>
        public Func<int, string, string?>? Validator
        {
            get => _validator;
            set
            {
                _validator = value;
                Validate();
            }
        }

        public int RecipeId
        {
            get => int.TryParse(_recipeIdText.Trim(), out int id) ? id : -1;
            set => RecipeIdText = value.ToString();
        }

        public string RecipeIdText
        {
            get => _recipeIdText;
            set
            {
                if (SetField(ref _recipeIdText, value ?? string.Empty))
                    OnInputChanged();
            }
        }

        public string RecipeName
        {
            get => _recipeName;
            set
            {
                if (SetField(ref _recipeName, value ?? string.Empty))
                    OnInputChanged();
            }
        }

        public string DisplayNamePreview
        {
            get
            {
                string name = RecipeName.Trim();
                if (string.IsNullOrEmpty(name)) return "-";
                return RecipeId > 0 ? $"{RecipeId}.{name}" : name;
            }
        }

        public string ValidationMessage
        {
            get => _validationMessage;
            private set
            {
                if (SetField(ref _validationMessage, value))
                    OnPropertyChanged(nameof(HasError));
            }
        }

        public bool HasError => string.IsNullOrEmpty(ValidationMessage) == false;

        public bool CanConfirm
        {
            get => _canConfirm;
            private set => SetField(ref _canConfirm, value);
        }

        private void OnInputChanged()
        {
            OnPropertyChanged(nameof(DisplayNamePreview));
            Validate();
        }

        private void Validate()
        {
            string message = string.Empty;
            bool valid = false;

            if (RecipeId < 0)
            {
                message = "Recipe ID must be a number (>= 0).";
            }
            else if (string.IsNullOrWhiteSpace(RecipeName))
            {
            }
            else
            {
                message = _validator?.Invoke(RecipeId, RecipeName.Trim()) ?? string.Empty;
                valid = string.IsNullOrEmpty(message);
            }

            ValidationMessage = message;
            CanConfirm = valid;
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            Validate();
            if (CanConfirm == false) return;

            this.DialogResult = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
        }

        private void DecreaseId_Click(object sender, RoutedEventArgs e)
        {
            RecipeId = Math.Max(0, RecipeId - 1);
        }

        private void IncreaseId_Click(object sender, RoutedEventArgs e)
        {
            RecipeId = Math.Max(0, RecipeId) + 1;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void TextBoxMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox textBox == false) return;
            if (textBox.IsReadOnly) return;

            VirtualKeyboard virtualKeyboard = new VirtualKeyboard(false)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Width = Application.Current.MainWindow.Width,
                Height = Application.Current.MainWindow.Height * 0.6,
                InputText = textBox.Text
            };

            if (virtualKeyboard.ShowDialog() == true)
            {
                textBox.Text = virtualKeyboard.InputText;
                textBox.CaretIndex = textBox.Text.Length;
            }
        }

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (Equals(field, value)) return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
