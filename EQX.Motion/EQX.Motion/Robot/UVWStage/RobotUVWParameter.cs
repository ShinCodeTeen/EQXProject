namespace EQX.Motion.Robot
{
    public class RobotUVWParameter : RobotParameter
    {
        public RobotUVWParameter()
        {
            ToolOffset = new double[3];
            MinCartesianLimits = new double[3];
            MaxCartesianLimits = new double[3];
            JointMinLimits = new double[3];
            JointMaxLimits = new double[3];
        }
    }
}
