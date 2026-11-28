using EQX.Core.Robot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EQX.Motion.Robot;

namespace EQX.Motion.Robot
{
    public class RobotDeltaTwoAxisParameter : RobotParameter
    {
        public RobotDeltaTwoAxisParameter()
        {
            ToolOffset = new double[2];
            MinCartesianLimits = new double[2];
            MaxCartesianLimits = new double[2];
            JointMinLimits = new double[2];
            JointMaxLimits = new double[2];
        }
    }

}
