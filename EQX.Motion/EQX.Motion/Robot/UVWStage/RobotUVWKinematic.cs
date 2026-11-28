using EQX.Core.Robot;
using System;

namespace EQX.Motion.Robot
{
    public class RobotUVWKinematic : CartesianRobotKinematicBase
    {
        private const double DegToRad = Math.PI / 180.0;
        private const double RadToDeg = 180.0 / Math.PI;

        /// <summary>
        /// A: Nửa khoảng cách giữa 2 trục song song U và W (mm).
        /// Khoảng cách thực tế giữa U và W theo phương Y là: Span = 2 * A.
        /// </summary>
        public double A { get; init; }

        /// <summary>
        /// B: Khoảng cách đòn bẩy từ tâm bàn đến trục V theo phương X (mm).
        /// </summary>
        public double B { get; init; }

        /// <summary>
        /// Hướng chuyển động của trục U (+1 hoặc -1)
        /// </summary>
        public int DirU { get; init; } = 1;

        /// <summary>
        /// Hướng chuyển động của trục V (+1 hoặc -1)
        /// </summary>
        public int DirV { get; init; } = 1;

        /// <summary>
        /// Hướng chuyển động của trục W (+1 hoặc -1)
        /// </summary>
        public int DirW { get; init; } = 1;

        /// <summary>
        /// Tọa độ tâm xoay X (Center of Rotation X), mặc định là 0.
        /// </summary>
        public double Xr { get; set; } = 0.0;

        /// <summary>
        /// Tọa độ tâm xoay Y (Center of Rotation Y), mặc định là 0.
        /// </summary>
        public double Yr { get; set; } = 0.0;

        /// <summary>
        /// Khởi tạo động học UVW.
        /// U, W là 2 trục song song chạy theo hướng X.
        /// V là trục đơn chạy theo hướng Y.
        /// dirU, dirV, dirW dùng để đảo chiều motor giữa trạm Cathode và Anode (+1 hoặc -1).
        /// </summary>
        public RobotUVWKinematic(
            double a,
            double b,
            int dirU = 1,
            int dirV = 1,
            int dirW = 1,
            double xr = 0.0,
            double yr = 0.0)
        {
            JointCount = 3;
            CartesianAxisCount = 3;
            A = a;
            B = b;
            DirU = (dirU >= 0) ? 1 : -1;
            DirV = (dirV >= 0) ? 1 : -1;
            DirW = (dirW >= 0) ? 1 : -1;
            Xr = xr;
            Yr = yr;
        }

        /// <summary>
        /// Động học thuận (Forward Kinematics): Tính tọa độ bàn (X, Y, RzDeg) từ vị trí 3 motor (U, V, W).
        /// U, W di chuyển theo hướng X. V di chuyển theo hướng Y.
        /// mode = true: Tính toán lượng giác chính xác cao.
        /// mode = false: Tính toán xấp xỉ tuyến tính góc nhỏ.
        /// </summary>
        public override bool ForwardKinematics(double[] jointPositions, out double[] cartesianPositions, bool mode = true)
        {
            cartesianPositions = new double[CartesianAxisCount];
            if (jointPositions == null || jointPositions.Length < JointCount)
            {
                return false;
            }

            if (Math.Abs(A) < 1e-9)
            {
                return false;
            }

            // Quy đổi vị trí motor theo chiều chuẩn của hệ trục
            double u_eff = jointPositions[0] * DirU;
            double v_eff = jointPositions[1] * DirV;
            double w_eff = jointPositions[2] * DirW;

            double span = 2.0 * A;

            if (mode)
            {
                // Công thức lượng giác chính xác tuyệt đối
                double sinRz = Math.Max(-1.0, Math.Min(1.0, (w_eff - u_eff) / span));
                double rzRad = Math.Asin(sinRz);

                // Trục U và W chạy theo X => X là chuyển động tịnh tiến trung bình
                double x = (u_eff + w_eff) / 2.0;

                // Trục V chạy theo Y => Y bù sai số cung tròn do xoay
                double y = v_eff - B * Math.Sin(rzRad);

                cartesianPositions[0] = x;
                cartesianPositions[1] = y;
                cartesianPositions[2] = rzRad * RadToDeg;
            }
            else
            {
                // Xấp xỉ tuyến tính góc nhỏ
                double rzRad = (w_eff - u_eff) / span;

                cartesianPositions[0] = (u_eff + w_eff) / 2.0;
                cartesianPositions[1] = v_eff - B * rzRad;
                cartesianPositions[2] = rzRad * RadToDeg;
            }

            return true;
        }

        /// <summary>
        /// Động học ngược (Inverse Kinematics): Tính vị trí lệnh cho 3 motor (U, V, W) từ mục tiêu bàn (X, Y, RzDeg).
        /// Có hỗ trợ tâm xoay (Xr, Yr) và tự động nhân hệ số hướng trục (DirU, DirV, DirW).
        /// mode = true: Công thức phi tuyến lượng giác chính xác.
        /// mode = false: Xấp xỉ tuyến tính góc nhỏ.
        /// </summary>
        public override bool InverseKinematics(double[] cartesianPositions, out double[] jointPositions, bool mode = true)
        {
            jointPositions = new double[JointCount];
            if (cartesianPositions == null || cartesianPositions.Length < CartesianAxisCount)
            {
                return false;
            }

            double x = cartesianPositions[0];
            double y = cartesianPositions[1];
            double rzRad = cartesianPositions[2] * DegToRad;

            double u_req, v_req, w_req;

            if (mode)
            {
                // Công thức phi tuyến chuẩn xác có tính đến tâm xoay (Xr, Yr)
                double sinT = Math.Sin(rzRad);
                double cosT1 = Math.Cos(rzRad) - 1.0;

                // Trục U và W chạy theo phương X (U ở +A, W ở -A):
                u_req = x - (A - Yr) * sinT - Xr * cosT1;
                w_req = x + (A + Yr) * sinT - Xr * cosT1;

                // Trục V chạy theo phương Y (V ở +B):
                v_req = y + (B - Xr) * sinT - Yr * cosT1;
            }
            else
            {
                // Xấp xỉ góc nhỏ quanh tâm xoay (Xr, Yr)
                u_req = x - (A - Yr) * rzRad;
                w_req = x + (A + Yr) * rzRad;
                v_req = y + (B - Xr) * rzRad;
            }

            // Áp dụng hướng trục cho từng motor
            jointPositions[0] = u_req * DirU;
            jointPositions[1] = v_req * DirV;
            jointPositions[2] = w_req * DirW;

            return true;
        }
    }
}
