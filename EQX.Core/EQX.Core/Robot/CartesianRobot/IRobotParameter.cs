using EQX.Core.Common;

namespace EQX.Core.Robot
{
    public interface IRobotParameter : INameable
    {
        /// <summary>
        /// Tọa độ bù công cụ (Tool Offset / TCP offset)
        /// </summary>
        double[] ToolOffset { get; set; }

        /// <summary>
        /// Giới hạn mềm tối thiểu trong không gian Cartesian
        /// </summary>
        double[] MinCartesianLimits { get; set; }

        /// <summary>
        /// Giới hạn mềm tối đa trong không gian Cartesian
        /// </summary>
        double[] MaxCartesianLimits { get; set; }
        /// <summary>
        /// Giới hạn mềm góc quay tối thiểu cho các khớp
        /// </summary>
        double[] JointMinLimits { get; set; }
        /// <summary>
        /// Giới hạn mềm góc quay tối đa cho các khớp
        /// </summary>
        double[] JointMaxLimits { get; set; }
    }
}
