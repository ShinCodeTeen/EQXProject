using EQX.Core.Motion;
using EQX.Core.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Motion.Robot
{
    public class SimulationRobotFactory : IRobotFactory
    {
        public IRobotMotion Create(int id, string name, IReadOnlyList<IMotion> axes, IRobotParameter parameter, IRobotKinematic kinematic)
        {
            return new SimulationRobot(id, name, axes, parameter, kinematic);
        }
    }
}
