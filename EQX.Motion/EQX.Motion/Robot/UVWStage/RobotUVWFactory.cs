using EQX.Core.Motion;
using EQX.Core.Robot;
using System;
using System.Collections.Generic;

namespace EQX.Motion.Robot
{
    public class RobotUVWFactory : IRobotFactory
    {
        private readonly IMotionMaster? _motionMaster;

        public RobotUVWFactory(IMotionMaster? motionMaster = null)
        {
            _motionMaster = motionMaster;
        }

        public IRobotMotion Create(int id, string name, IReadOnlyList<IMotion> axes, IRobotParameter parameter, IRobotKinematic kinematic)
        {
            if (parameter is not RobotUVWParameter)
                throw new ArgumentException("RobotUVWParameter required", nameof(parameter));
            if (kinematic is not RobotUVWKinematic)
                throw new ArgumentException("RobotUVWKinematic required", nameof(kinematic));

            return new RobotUVW(id, name, axes, parameter, kinematic, _motionMaster);
        }
    }
}
