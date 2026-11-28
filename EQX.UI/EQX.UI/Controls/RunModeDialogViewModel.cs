using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace EQX.UI.Controls
{
    public class RunModeDialogViewModel<T> : ObservableObject where T : struct, Enum
    {
        public RunModeDialogViewModel(IEnumerable<T> modes, T? currentMode = null)
        {
            Modes = new ObservableCollection<RunModeItem<T>>(
                modes.Select(m => new RunModeItem<T>(m, currentMode.HasValue && EqualityComparer<T>.Default.Equals(m, currentMode.Value))));
            SelectModeCommand = new RelayCommand<T>(mode =>
            {
                SelectedMode = mode;
                RequestClose?.Invoke();
            });
            CloseCommand = new RelayCommand(() => RequestClose?.Invoke());
        }

        public ObservableCollection<RunModeItem<T>> Modes { get; }

        public T? SelectedMode { get; private set; }

        public IRelayCommand<T> SelectModeCommand { get; }

        public IRelayCommand CloseCommand { get; }

        public event Action? RequestClose;
    }

    public class RunModeItem<T> where T : struct, Enum
    {
        public RunModeItem(T mode, bool isCurrent)
        {
            Mode = mode;
            IsCurrent = isCurrent;
        }

        public T Mode { get; }
        public string Name => Mode.ToString();
        public bool IsCurrent { get; }
    }
}
