using EQX.Core.Motion;

namespace EQX.Motion.ByVendor.WMX
{
    public class MotionWmxFactory : IMotionFactoryWithMaster<IMotion>
    {
        public IMotionMaster MotionMaster { get; }

        public MotionWmxFactory(MotionMasterWmx motionMaster)
        {
            MotionMaster = motionMaster ?? throw new ArgumentNullException(nameof(motionMaster));
        }

        public IMotion Create(int id, string name, IMotionParameter parameter)
        {
            if (parameter is not MotionWmxParameter wmxParameter)
            {
                throw new ArgumentException("MotionWmxParameter required", nameof(parameter));
            }

            return new MotionWmx(id, name, wmxParameter)
            {
                MotionMaster = (MotionMasterWmx)MotionMaster,
            };
        }
    }
}
