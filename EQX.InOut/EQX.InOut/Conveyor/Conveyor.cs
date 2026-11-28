using EQX.Core.InOut;

namespace EQX.InOut
{
    public class Conveyor : ConveyorBase
    {
        public Conveyor(IDInput inError, IDOutput outRun, IDOutput outRunReverse, IDOutput outStop)
            : base(inError, outRun, outRunReverse, outStop)
        {
        }

        #region Override methods
        protected override void RunAction()
        {
            if (OutRun == null) return;
            OutRun.Value = true;
        }

        protected override void RunReverseAction()
        {
            if (OutReverseRun == null) return;
            OutReverseRun.Value = true;
        }

        protected override void StopAction()
        {
            if (OutStop != null)
            {
                OutStop.Value = true;
            }
            else if (OutRun != null)
            {
                OutRun.Value = false;
            }
        }

        #endregion
    }
}
