using EQX.Core.Motion;

namespace EQX.Core.Robot
{ 
    public interface IRobotFactory
    {
        IRobotMotion Create(int id, string name, IReadOnlyList<IMotion> axes, IRobotParameter parameter,IRobotKinematic kinematic);
    }
}
