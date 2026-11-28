using EQX.Core.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Motion
{
    public class CartesianRobotKinematicBase : IRobotKinematic
    {
        public int JointCount { get; init; }
        public int CartesianAxisCount { get; init; }

        public virtual bool ForwardKinematics(double[] jointPositions, out double[] cartesianPositions, bool mode = true)
        {
            cartesianPositions = new double[CartesianAxisCount];
            return true;
        }

        public virtual bool InverseKinematics(double[] cartesianPositions, out double[] jointPositions, bool mode = true)
        {
            jointPositions = new double[JointCount];
            return true;
        }
    }
}
