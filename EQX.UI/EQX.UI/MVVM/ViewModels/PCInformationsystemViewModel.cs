using EQX.Core.Common;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace EQX.UI.MVVM
{
    public class DiskInfoModel
    {
        public string DriveName { get; set; }
        public double FreeGB { get; set; }
        public double TotalGB { get; set; }
        public double UsedPercent { get; set; }
    }

    public class PCInformationsystemViewModel : INotifyPropertyChanged
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MemoryStatusEx
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

        private readonly NonOverlappingTimer timer;
        private readonly PerformanceCounter cpuCounter;

        public ObservableCollection<DiskInfoModel> Disks { get; set; }
            = new ObservableCollection<DiskInfoModel>();

        private double cpuPercent;
        public double CpuPercent
        {
            get => cpuPercent;
            set
            {
                cpuPercent = value;
                OnPropertyChanged();
                CpuText = $"{cpuPercent:F1}%";
            }
        }

        private string cpuText;
        public string CpuText
        {
            get => cpuText;
            set
            {
                cpuText = value;
                OnPropertyChanged();
            }
        }

        private double ramPercent;
        public double RamPercent
        {
            get => ramPercent;
            set
            {
                ramPercent = value;
                OnPropertyChanged();
            }
        }

        private string ramText;
        public string RamText
        {
            get => ramText;
            set
            {
                ramText = value;
                OnPropertyChanged();
            }
        }

        public PCInformationsystemViewModel()
        {
            cpuCounter = new PerformanceCounter(
                "Processor",
                "% Processor Time",
                "_Total");

            var uiDispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
            timer = new NonOverlappingTimer(1000);

            timer.Elapsed += Timer_Tick;

            timer.Start();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            try
            {
                Application.Current?.Dispatcher?.Invoke(() =>
                {
                    UpdateAll();
                });
            }
            catch
            {

            }
        }

        private void UpdateAll()
        {
            UpdateCPU();
            UpdateRAM();
            UpdateDisk();
        }

        private void UpdateCPU()
        {
            CpuPercent = cpuCounter.NextValue();
        }

        private void UpdateRAM()
        {
            var memoryStatus = new MemoryStatusEx
            {
                dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>()
            };

            if (GlobalMemoryStatusEx(ref memoryStatus) == false || memoryStatus.ullTotalPhys == 0)
            {
                return;
            }

            double total =
                memoryStatus.ullTotalPhys / 1024.0 / 1024 / 1024;

            double available =
                memoryStatus.ullAvailPhys / 1024.0 / 1024 / 1024;

            double used = total - available;

            RamPercent = used / total * 100;

            RamText =
                $"{used:F1} / {total:F1} GB ({RamPercent:F1}%)";
        }

        private void UpdateDisk()
        {
            Disks.Clear();

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady)
                    continue;

                double total =
                    drive.TotalSize / 1024.0 / 1024 / 1024;

                double free =
                    drive.TotalFreeSpace / 1024.0 / 1024 / 1024;

                double usedPercent =
                    ((total - free) / total) * 100;

                Disks.Add(new DiskInfoModel
                {
                    DriveName = drive.Name,
                    FreeGB = free,
                    TotalGB = total,
                    UsedPercent = usedPercent
                });
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(
            [CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }
    }
}
