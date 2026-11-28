using EQX.Core.InOut;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.InOut
{
    public class EjectorAnalog : EjectorBase
    {
        private Func<bool> _vacuumStatus;

        private CancellationTokenSource cts;

        public EjectorAnalog(Func<bool> vacuumStatus, IDOutput vacuumOutput, IDInput? vacuumInput = null, IDOutput? blowOutput = null)
            : base(vacuumOutput, vacuumInput, blowOutput)
        {
            _vacuumStatus = vacuumStatus;

            cts = new CancellationTokenSource();
            Task.Factory.StartNew(async () =>
            {
                while (true)
                {
                    OnPropertyChanged(nameof(IsVacuumOn));
                    await Task.Delay(200);
                }
            }, cts.Token);
        }

        protected override bool GetVacuumStatus()
        {
            return _vacuumStatus.Invoke();
        }
    }
}
