using CommunityToolkit.Mvvm.ComponentModel;
using EQX.Core.Robot;
using System;

namespace EQX.Motion.Robot
{
    public class RobotStatus : ObservableObject, IRobotStatus
    {
        private bool _isConnected;
        private bool _isServoOn;
        private bool _isHomeDone;
        private bool _hwHomeSensorDetect;
        private bool _isMoving;
        private bool _isAlarm;
        private double[] _currentCartesianPosition = Array.Empty<double>();
        private double[] _currentJointPosition = Array.Empty<double>();

        public bool IsConnected
        {
            get => _isConnected;
            set => SetProperty(ref _isConnected, value);
        }

        public bool IsServoOn
        {
            get => _isServoOn;
            set => SetProperty(ref _isServoOn, value);
        }

        public bool IsHomeDone
        {
            get => _isHomeDone;
            set => SetProperty(ref _isHomeDone, value);
        }
        public bool HwHomeSensorDetect
        {
            get { return _hwHomeSensorDetect; }
            set 
            {
                _hwHomeSensorDetect = value;
                OnPropertyChanged();
            }
        }

        public bool IsMoving
        {
            get => _isMoving;
            set => SetProperty(ref _isMoving, value);
        }

        public bool IsAlarm
        {
            get => _isAlarm;
            set => SetProperty(ref _isAlarm, value);
        }

        public double[] CurrentCartesianPosition
        {
            get => _currentCartesianPosition;
            set
            {
                _currentCartesianPosition = value;
                OnPropertyChanged();
            }
        }

        public double[] CurrentJointPosition
        {
            get => _currentJointPosition;
            set
            {
                _currentJointPosition = value;
                OnPropertyChanged();
            }
        }
    }
}
