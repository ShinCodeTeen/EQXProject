namespace EQX.Core.Robot
{
    public interface IRobotKinematic
    {
        /// <summary>
        /// Số bậc tự do (số trục) của robot.
        /// </summary>
        int JointCount { get; }
        /// <summary>
        ///   Số lượng chiều không gian chuyển động của robot
        /// </summary>
        int CartesianAxisCount { get; }

        /// <summary>
        /// Động học thuận: tính toán tọa độ Cartesian đầu công tác (TCP) từ tọa độ các trục khớp (Joints).
        /// </summary>
        /// <param name="jointPositions">Mảng tọa độ các khớp (mm hoặc độ).</param>
        /// <param name="cartesianPositions">Mảng tọa độ đầu công tác Cartesian tính được (X, Y, Z...).</param>
        /// <returns>True nếu tính toán thành công; False nếu không hợp lệ.</returns>
        bool ForwardKinematics(double[] jointPositions, out double[] cartesianPositions, bool mode = true);

        /// <summary>
        /// Động học nghịch: tính toán tọa độ các trục khớp (Joints) từ tọa độ mục tiêu Cartesian (TCP).
        /// </summary>
        /// <param name="cartesianPositions">Mảng tọa độ mục tiêu Cartesian (X, Y, Z...).</param>
        /// <param name="jointPositions">Mảng tọa độ các trục khớp giải được.</param>
        /// <returns>True nếu tọa độ mục tiêu khả thi và giải được động học; False nếu ngoài vùng với tới hoặc kỳ dị.</returns>
        bool InverseKinematics(double[] cartesianPositions, out double[] jointPositions, bool mode = true);

    }
}
