using EQX.Core.Robot;
using System;

namespace EQX.Motion.Robot
{
    /// <summary>
    /// Động học cho Robot song phẳng 2 trục (Five-Bar Parallel Delta Robot).
    /// </summary>
    public class RobotDeltaTwoAxisKinematic : CartesianRobotKinematicBase
    {
        private const double RadtoDeg = 180.0 / Math.PI;
        private const double DegtoRad = Math.PI / 180.0;

        /// <summary>Chiều dài tay chủ động 1 (Active Link 1 / Crank 1) [mm]</summary>
        public double L1 { get; init; }
        /// <summary>Chiều dài tay bị động 1 (Passive Link 1 / Coupler 1) [mm]</summary>
        public double L2 { get; init; }
        /// <summary>Chiều dài tay bị động 2 (Passive Link 2 / Coupler 2) [mm]</summary>
        public double L3 { get; init; }
        /// <summary>Chiều dài tay chủ động 2 (Active Link 2 / Crank 2) [mm]</summary>
        public double L4 { get; init; }
        /// <summary>Khoảng cách giữa 2 tâm trục động cơ (Base Distance) [mm]</summary>
        public double L5 { get; init; }
        /// <summary>Khoảng cách tâm khớp đầu gắp (End-Effector Width) [mm]</summary>
        public double L6 { get; init; }

        public RobotDeltaTwoAxisKinematic(double L1, double L2, double L3, double L4, double L5, double L6)
        {
            JointCount = 2;
            CartesianAxisCount = 2;
            this.L1 = L1;
            this.L2 = L2;
            this.L3 = L3;
            this.L4 = L4;
            this.L5 = L5;
            this.L6 = L6;
        }

        public override bool ForwardKinematics(double[] jointPositions, out double[] cartesianPositions, bool mode = true)
        {
            cartesianPositions = new double[CartesianAxisCount];
            if (jointPositions == null || jointPositions.Length < JointCount)
            {
                return false;
            }

            int sign = mode ? 1 : -1;
            double Q0_rad = jointPositions[0] * DegtoRad;
            double Q1_rad = jointPositions[1] * DegtoRad;
            double sinQ0 = Math.Sin(Q0_rad);
            double cosQ0 = Math.Cos(Q0_rad);
            double sinQ1 = Math.Sin(Q1_rad);
            double cosQ1 = Math.Cos(Q1_rad);
            double A = L1 * L1 - L2 * L2 + L3 * L3 + L4 * L4 + L5 * L5 + L6 * L6;

            double B = -2 * L1 * L3 * sinQ0 + 2 * L3 * L4 * sinQ1;

            double C = -2 * L1 * L3 * cosQ0
               - 2 * L3 * L4 * cosQ1
               + 2 * L3 * L6 - 2 * L3 * L5;

            double D = -2 * L1 * L4 * sinQ0 * sinQ1
                       + 2 * L1 * L4 * cosQ0 * cosQ1
                       - 2 * L1 * L6 * cosQ0
                       + 2 * L1 * L5 * cosQ0
                       - 2 * L4 * L6 * cosQ1
                       + 2 * L4 * L5 * cosQ1
                       - 2 * L5 * L6;
            double delta_term = A - C + D;
            double discriminant = B * B - delta_term * (A + C + D);
            if (discriminant < 0 || Math.Abs(delta_term) < 1e-9)
            {
                return false;
            }
            double delta = (-B + sign * Math.Sqrt(discriminant)) / delta_term;

            double theta3 = 2 * Math.Atan(delta);

            cartesianPositions[0] = 0.5 * L5 + L4 * cosQ1 - L3 * Math.Cos(theta3) - 0.5 * L6;
            cartesianPositions[1] = -L4 * sinQ1 - L3 * Math.Sin(theta3);
            return true;
        }

        public override bool InverseKinematics(double[] cartesianPositions, out double[] jointPositions, bool mode = true)
        {
            jointPositions = new double[JointCount];
            if (cartesianPositions == null || cartesianPositions.Length < CartesianAxisCount)
            {
                return false;
            }

            int sign1 = mode ? -1 : 1;
            double A1 = cartesianPositions[0] * cartesianPositions[0] + cartesianPositions[1] * cartesianPositions[1] + L1 * L1 - L2 * L2 + 0.25 * L5 * L5 + 0.25 * L6 * L6;
            double B1 = 2 * cartesianPositions[0] * L1 + L1 * L5 - L1 * L6;
            double C1 = 2 * cartesianPositions[1] * L1;
            double D1 = cartesianPositions[0] * L5 - cartesianPositions[0] * L6 - 0.5 * L5 * L6;
            double term1 = A1 - B1 + D1;
            double disc1 = C1 * C1 - term1 * (A1 + B1 + D1);

            if (disc1 < 0) return false; // Tọa độ nằm ngoài tầm với của tay trái

            if (Math.Abs(term1) < 1e-9) // Tránh lỗi chia cho 0 khi góc tiệm cận 180 độ
            {
                if (Math.Abs(C1) < 1e-9)
                {
                    jointPositions[0] = (sign1 == 1 ? 180.0 : -180.0);
                }
                else
                {
                    jointPositions[0] = 2.0 * Math.Atan(-(A1 + B1 + D1) / (2.0 * C1)) * RadtoDeg;
                }
            }
            else
            {
                double sigma = (-C1 + sign1 * Math.Sqrt(disc1)) / term1;
                jointPositions[0] = 2.0 * Math.Atan(sigma) * RadtoDeg;
            }

            int sign2 = mode ? -1 : 1;
            double A2 = cartesianPositions[0] * cartesianPositions[0] + cartesianPositions[1] * cartesianPositions[1] + L4 * L4 - L3 * L3 + 0.25 * L5 * L5 + 0.25 * L6 * L6;
            double B2 = -2 * cartesianPositions[0] * L4 + L4 * L5 - L4 * L6;
            double C2 = 2 * cartesianPositions[1] * L4;
            double D2 = -cartesianPositions[0] * L5 + cartesianPositions[0] * L6 - 0.5 * L5 * L6;

            double term2 = A2 - B2 + D2;
            double disc2 = C2 * C2 - term2 * (A2 + B2 + D2);

            if (disc2 < 0) return false; // Tọa độ nằm ngoài tầm với của tay phải

            if (Math.Abs(term2) < 1e-9) // Tránh lỗi chia cho 0 khi góc tiệm cận 180 độ
            {
                if (Math.Abs(C2) < 1e-9)
                {
                    jointPositions[1] = (sign2 == 1 ? 180.0 : -180.0);
                }
                else
                {
                    jointPositions[1] = 2.0 * Math.Atan(-(A2 + B2 + D2) / (2.0 * C2)) * RadtoDeg;
                }
            }
            else
            {
                double rho = (-C2 + sign2 * Math.Sqrt(disc2)) / term2;
                jointPositions[1] = 2.0 * Math.Atan(rho) * RadtoDeg;
            }

            return true;
        }
    }
}
