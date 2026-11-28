using EQX.Core.Motion;
using EQX.Core.Robot;

namespace EQX.Motion.Robot.DeltaTwoAxis
{
    public class RobotDeltaTwoAxisFactory : IRobotFactory
    {
        private readonly IMotionMaster? _motionMaster;

        public RobotDeltaTwoAxisFactory(IMotionMaster? motionMaster = null)
        {
            _motionMaster = motionMaster;
        }

        public IRobotMotion Create(int id, string name, IReadOnlyList<IMotion> axes, IRobotParameter parameter, IRobotKinematic kinematic)
        {
            if (parameter is not RobotDeltaTwoAxisParameter)
            {
                throw new ArgumentException("RobotDeltaTwoAxisParameter required", nameof(parameter));
            }
            if (kinematic is not RobotDeltaTwoAxisKinematic)
            {
                throw new ArgumentException("RobotDeltaTwoAxisKinematic required", nameof(kinematic));
            }
            return new RobotDeltaTwoAxis(id, name, axes, parameter, kinematic, _motionMaster);
        }
    }
}
