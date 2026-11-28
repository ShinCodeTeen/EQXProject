using EQX.Core.Motion;

namespace EQX.Motion
{
    public class MotionFas16000Factory : IMotionFactory<IMotion>
    {
        public IMotion Create(int id, string name, IMotionParameter parameter)
        {
            return new MotionFas16000(id, name, parameter);
        }
    }
}
