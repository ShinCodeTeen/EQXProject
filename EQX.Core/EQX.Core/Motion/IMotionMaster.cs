namespace EQX.Core.Motion
{
    public interface IMotionMaster
    {
        int NumberOfDevices { get; }

        ulong ControllerId { get; }

        bool IsConnected { get; }

        bool Connect();
        bool Disconnect();

        /// <summary>
        /// Thực thi nội suy đường thẳng đa trục (Linear Interpolation)
        /// </summary>
        /// <param name="axisIds">Danh sách ID các trục tham gia nội suy.</param>
        /// <param name="targetPositions">Tọa độ mục tiêu tương ứng từng trục (xung).</param>
        /// <param name="velocity">Vận tốc nội suy (xung/s).</param>
        /// <param name="acc">Gia tốc (xung/s^2).</param>
        /// <param name="dec">Giảm tốc (xung/s^2).</param>
        bool StartLinearInterpolation(int[] axisIds, double[] targetPositions, double velocity, double acc, double dec);

        /// <summary>
        /// Thực thi nội suy theo chuỗi điểm liên tục (Continuous Path / Spline)
        /// </summary>
        /// <param name="channelId">Mã kênh buffer nội suy.</param>
        /// <param name="axisIds">Danh sách ID các trục tham gia nội suy.</param>
        /// <param name="trajectoryPositions">Danh sách các điểm vị trí qua các bước (xung).</param>
        /// <param name="velocity">Vận tốc nội suy (xung/s).</param>
        /// <param name="acc">Gia tốc (xung/s^2).</param>
        /// <param name="dec">Giảm tốc (xung/s^2).</param>
        bool StartContinuousTrajectory(int channelId, int[] axisIds, IReadOnlyList<double[]> trajectoryPositions, double velocity, double acc, double dec);
    }
}
