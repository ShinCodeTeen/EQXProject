using EQX.Core.Communication;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace EQX.UI.MVVM
{
    /// <summary>
    /// Interaction logic for TPMLossWindowV2.xaml
    /// Same behavior as <see cref="TPMLossWindow"/>, layout follows the TPM Loss code table (EQP STATE / TP Index / Description / Code).
    /// </summary>
    public partial class TPMLossWindowV2 : Window
    {
        public ETPMLossDesciption? SelectedTPMMode { get; set; }
        public TPMLossWindowV2()
        {
            DataContextChanged += TPMLossWindow_DataContextChanged;
            InitializeComponent();
            DataContext = new TPMLossViewModel();
        }

        private void TPMLossWindow_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (DataContext is TPMLossViewModel viewModel && viewModel.CloseAction == null)
            {
                viewModel.CloseAction = (result) =>
                {
                    this.DialogResult = result;
                    SelectedTPMMode = viewModel.SelectedTPMMode;
                };
            }
        }

        private void BreakDown_Manual_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.BREAKDOWN_MANUAL);
        }

        /// <summary>
        /// Select the TPM mode only after the button is held for 2.5s (same as TPMLossWindow)
        /// </summary>
        private void SelectTPMMode(MouseButtonEventArgs e, ETPMLossDesciption tPMLossDesciption)
        {
            if (this.DataContext is TPMLossViewModel tPMLossViewModel == false) return;

            var sw = new Stopwatch();
            sw.Start();

            Task.Run(() =>
            {
                while (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
                {
                    if (sw.ElapsedMilliseconds > 2500)
                    {
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            tPMLossViewModel.SelectedTPMMode = tPMLossDesciption;
                        });
                        break;
                    }
                    Thread.Sleep(5);
                }
            });
        }

        private void Regular_PM_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.REGULAR_PM);
        }

        private void ChangeSameModel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.CHANGE_SAME_MODEL);
        }

        private void ChangeDifferentModel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.CHANGE_DIFFERENT_MODEL);
        }

        private void ImproveEquipment_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.IMPPROVE_EQUIPMENT_EE);
        }

        private void ImproveProcessing_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.IMPPROVE_PROCESSING_EI);
        }

        private void SetupNewProduct_MouseDown(object sender, MouseButtonEventArgs e)
        {
            SelectTPMMode(e, ETPMLossDesciption.SETUP_NEW_PRODUCT);
        }
    }
}
