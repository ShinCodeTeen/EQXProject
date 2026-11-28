using EQX.Core.Robot;
namespace EQX.Motion.Robot
{
    /// <summary>
    /// Lớp triển khai cơ bản cho cấu hình tham số robot.
    /// </summary>
    public class RobotParameter : IRobotParameter
    {
        public string Name { get; set; } = string.Empty;
        public double[] ToolOffset { get; set; } = Array.Empty<double>();
        public double[] MinCartesianLimits { get; set; } = Array.Empty<double>();
        public double[] MaxCartesianLimits { get; set; } = Array.Empty<double>();
        public double[] JointMinLimits { get; set; } = Array.Empty<double>();
        public double[] JointMaxLimits { get; set; } = Array.Empty<double>();
    }
}
