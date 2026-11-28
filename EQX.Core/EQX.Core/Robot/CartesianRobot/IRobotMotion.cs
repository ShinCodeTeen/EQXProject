using EQX.Core.Common;
using EQX.Core.Motion;

namespace EQX.Core.Robot
{
    public interface IRobotMotion : IHandleConnection, IIdentifier
    {
        /// <summary>
        /// Danh sách các trục động cơ cấu thành robot
        /// </summary>
        IReadOnlyList<IMotion> Axes { get; }

        /// <summary>
        /// Module động học của robot
        /// </summary>
        IRobotKinematic Kinematic { get; }

        /// <summary>
        /// Cấu hình tham số của robot
        /// </summary>
        IRobotParameter Parameter { get; }

        /// <summary>
        /// Trạng thái thời gian thực của robot
        /// </summary>
        IRobotStatus Status { get; }

        /// <summary>
        /// Thông báo lỗi gần nhất khi bị từ chối lệnh di chuyển
        /// </summary>
        string LastError { get; }

        /// <summary>
        /// Sự kiện phát ra khi một lệnh di chuyển bị từ chối kèm theo lý do chi tiết
        /// </summary>
        event Action<string>? OnMotionRejected;

        /// <summary>
        /// Khởi tạo robot và các trục động cơ
        /// </summary>
        bool Initialization();

        /// <summary>
        /// Bật servo tất cả các trục
        /// </summary>
        bool MotionOn();

        /// <summary>
        /// Tắt servo tất cả các trục
        /// </summary>
        bool MotionOff();

        /// <summary>
        /// Về gốc (Homing) các trục robot
        /// </summary>
        bool SearchOrigin();

        /// <summary>
        /// Dừng chuyển động
        /// </summary>
        bool Stop();

        /// <summary>
        /// Reset lỗi / cảnh báo
        /// </summary>
        bool AlarmReset();

        /// <summary>
        /// Di chuyển PTP (Point-To-Point) tới vị trí Cartesian
        /// </summary>
        /// <param name="cartesianPositions">Tọa độ mục tiêu Cartesian (mm).</param>
        /// <param name="vel">Vận tốc di chuyển (mm/s hoặc độ/s).</param>
        bool MovePtp(double[] cartesianPositions, double vel = 50.0);

        /// <summary>
        /// Di chuyển nội suy đường thẳng (Linear) tới vị trí Cartesian.
        /// </summary>
        /// <param name="cartesianPositions">Tọa độ mục tiêu Cartesian (mm).</param>
        /// <param name="vel">Vận tốc di chuyển (mm/s hoặc độ/s).</param>
        bool MoveLinear(double[] cartesianPositions, double vel = 50.0);

        /// <summary>
        /// Di chuyển nội suy cung tròn (Circular) qua điểm trung gian tới điểm đích.
        /// </summary>
        /// <param name="endPositions">Tọa độ điểm kết thúc (mm).</param>
        /// <param name="arcHeight">Độ cao vồng lên ở giữa (mm).</param>
        /// <param name="vel">Vận tốc di chuyển (mm/s hoặc độ/s).</param>
        bool MoveCircular(double[] endPositions,double arcHeight, double vel = 50.0);

        /// <summary>
        /// Chạy Jog theo trục tọa độ Cartesian.
        /// </summary>
        /// <param name="coordinate">Trục tọa độ (X, Y, Z...).</param>
        /// <param name="isPositive">True: Chiều dương (+); False: Chiều âm (-).</param>
        /// <param name="vel">Vận tốc di chuyển (mm/s).</param>
        void MoveJogCartesian(ECoordinate coordinate, bool isPositive, double vel = 50.0);

        /// <summary>
        /// Chạy Jog theo từng trục động cơ (Joint).
        /// </summary>
        /// <param name="axisIndex">Chỉ số trục (0, 1, 2...).</param>
        /// <param name="isPositive">True: Chiều dương (+); False: Chiều âm (-).</param>
        /// <param name="vel">Vận tốc di chuyển (độ/s).</param>
        void MoveJogJoint(int axisIndex, bool isPositive, double vel = 50.0);
        /// <summary>
        /// Kiểm tra xem robot có đang ở vị trí mong muốn hay không.
        /// </summary>
        /// <param name="dpositions">Tọa độ mục tiêu.</param>
        /// <param name="allowdiff">Sai số cho phép.</param>
        bool IsOnPosition(double[] dpositions, double allowdiff);

        /// <summary>
        /// Kiểm tra các điều kiện an toàn trước khi robot thực hiện di chuyển:
        /// 1. IsConnected, 2. IsAlarm, 3. IsServoOn, 4. IsMoving, 5. IsHomeDone, 6. Target Position.
        /// </summary>
        /// <param name="actionName">Tên hành động / lệnh di chuyển.</param>
        /// <param name="targetCartesian">Tọa độ mục tiêu Cartesian (null nếu không kiểm tra đích).</param>
        /// <param name="checkHome">Có kiểm tra trạng thái Home hay không.</param>
        /// <param name="checkMoving">Có kiểm tra xem robot có đang bận di chuyển không.</param>
        bool CheckReadyToMove(string actionName, double[]? targetCartesian = null, bool checkHome = true, bool checkMoving = true);

        /// <summary>
        /// Kiểm tra tổng hợp điểm đến: tọa độ Cartesian hợp lệ, giải được động học nghịch và góc khớp đích nằm trong giới hạn.
        /// </summary>
        /// <param name="cartesianPositions">Tọa độ mục tiêu Cartesian.</param>
        /// <param name="targetJoints">Góc khớp tương ứng sau khi giải nghịch học.</param>
        bool CheckTargetPosition(double[] cartesianPositions, out double[] targetJoints);

        /// <summary>
        /// Kiểm tra tọa độ Cartesian có nằm trong giới hạn cho phép hay không
        /// </summary>
        /// <param name="cartesianPositions">Tọa độ Cartesian cần kiểm tra.</param>
        bool CheckCartesianLimits(double[] cartesianPositions);

        /// <summary>
        /// Kiểm tra góc quay các khớp có nằm trong giới hạn cho phép hay không
        /// </summary>
        /// <param name="jointPositions">Góc khớp cần kiểm tra.</param>
        bool CheckJointLimits(double[] jointPositions);
    }
}
