namespace EQX.Core.Robot
{
    public interface IRobotStatus
    {
        bool IsConnected { get; }
        bool IsServoOn { get; }
        bool IsHomeDone { get; }
        bool IsMoving { get; }
        bool IsAlarm { get; }
        bool HwHomeSensorDetect { get; }
        double[] CurrentCartesianPosition { get; }
        double[] CurrentJointPosition { get; }
    }
}
