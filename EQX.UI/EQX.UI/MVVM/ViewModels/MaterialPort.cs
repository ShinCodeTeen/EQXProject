using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EQX.Core.Communication.CIM;
using EQX.Core.Communication.CIM.Custom;
using EQX.Core.Communication.CIM.Custom.WordArea;
using EQX.UI.Controls;
using log4net;
using System.Windows.Input;
using TOPENG_Device;

namespace EQX.UI.MVVM
{
    public class MaterialPort : MaterialKittingPlcToCimArea
    {
        private readonly ICIMMapHelper _mapHelper;
        private bool _IsCurrentActived;
        #region Properties
        public EMaterialKittingCEID LastKittingCEID { get; private set; }
        public int Id { get; set; }
        public string Name { get; set; }

        public bool IsCurrentActived
        {
            get { return _IsCurrentActived; }
            set
            {
                _IsCurrentActived = value;
                OnPropertyChanged(nameof(IsCurrentActived));
            }
        }

        public string ManualInputID { get; set; }

        public string Result { get; set; }
        public string ReplyText { get; set; }
        #endregion

        #region Events
        public event EventHandler OnKittingSending;
        public event EventHandler OnKittingSent;

        public event EventHandler OnCancelSending;
        public event EventHandler OnCancelSent;

        public MaterialAssemblyPlcToCimArea MaterialAssemblyArea;
        #endregion

        public MaterialPort(ICIMMapHelper mapHelper)
        {
            _mapHelper = mapHelper;
            MaterialAssemblyArea = new MaterialAssemblyPlcToCimArea();
        }

        public void UIUpdate()
        {

            OnPropertyChanged(nameof(MaterialID));
            OnPropertyChanged(nameof(MaterialState));
            OnPropertyChanged(nameof(State));
            OnPropertyChanged(nameof(TotalQty));
            OnPropertyChanged(nameof(RemainQty));
            OnPropertyChanged(nameof(UseQty));
            OnPropertyChanged(nameof(Result));
            OnPropertyChanged(nameof(ReplyText));
        }

        public void KittingFeedback(MaterialInfoSendCimtoPLCArea cimArea)
        {
            if (this.LastKittingCEID == EMaterialKittingCEID.KITTING)
            {
                this.MaterialState = "1";
                this.State = "1";
                this.TotalQty = cimArea.MaterialTotalQTY;
                this.UseQty = cimArea.MaterialUseQTY;
                this.UIUpdate();

                EquipEventHelpers.MaterialInfoSendKitting(this);
            }

            if (this.LastKittingCEID == EMaterialKittingCEID.KITTING_CANCEL)
            {
                this.MaterialState = "1";
                this.State = "1";
                this.TotalQty = 0;
                this.UseQty = 0;
                this.UIUpdate();

                EquipEventHelpers.MaterialInfoSendCancel(this);
            }
        }

        #region Commands
        public ICommand ActiveCommand
        {
            get
            {
                return new RelayCommand(() =>
                {
                    IsCurrentActived = true;
                    OnPropertyChanged(nameof(IsCurrentActived));
                });
            }
        }

        public ICommand MaterialKitting
        {
            get
            {
                return new RelayCommand(async () =>
                {
                    if (CurrentBatchID == string.Empty)
                    {
                        MessageBoxEx.ShowDialog("INPUT MATERIAL KITTING CODE...");
                        return;
                    }
                    if (BatchID != string.Empty)
                    {
                        MessageBoxEx.ShowDialog("MATERIAL KITTING [ CANCEL ] FIRST...");
                        return;
                    }
                    else 
                    {
                    BatchID = CurrentBatchID;
                    Result = "Kitting...";
                    OnKittingSending?.Invoke(this, null);
                    lastKitting = DateTime.Now;
                    OnPropertyChanged(nameof(Result));
                    base.MaterialState = "1";
                    base.PortID = Id.ToString();
                    base.State = "1";
                    LastKittingCEID = EMaterialKittingCEID.KITTING;

                    EquipEventHelpers.MaterialKitting(this);
                    OnKittingSent?.Invoke(this, null);
                    CurrentBatchID = string.Empty;
                    }
                });
            }
        }

        public MaterialAssemblyPlcToCimArea MaterialAssemble(string PPID, string cellID, string productID = null, string stepID = null)
        {
            UseQty += 1;
            UIUpdate();

            // Snapshot per cell — do not reuse one shared instance for Left/Right.
            var area = new MaterialAssemblyPlcToCimArea
            {
                BatchID = BatchID,
                BatchName = BatchName,
                CellID = cellID,
                PPID = PPID,
                ProductID = productID ?? string.Empty,
                StepID = stepID ?? string.Empty,
                ID = BatchID,
                Type = Type,
                ST = MaterialState,
                PortID = Id.ToString(),
                State = State,
                TotalQty = TotalQty,
                UseQty = UseQty,
                // Per-cell consume for this assemble event (not cumulative UseQty)
                AssemQty = UseQty,
                NGQty = 0,
                RemainQty = RemainQty,
                ProductQty = 1,
                ProcessUseQty = 1,
                ProcessAssemQty = 1,
                ProcessNGQty = 0,
                SupplyReqQty = 1,
            };

            MaterialAssemblyArea = area;

            return area;
        }

        public ICommand MaterialCancel
        {
            get
            {
                return new RelayCommand(() =>
                {
                    //if (BatchID == null || BatchID == string.Empty)
                    //{
                    //    return;
                    //}
                    Result = "Cancelling...";
                    OnCancelSending?.Invoke(this, null);
                    lastCancelling = DateTime.Now;

                    OnPropertyChanged(nameof(Result));
                    base.MaterialState = "1";
                    base.PortID = Id.ToString();
                    base.State = "1";
                    LastKittingCEID = EMaterialKittingCEID.KITTING_CANCEL;

                    EquipEventHelpers.MaterialCancel(this);
                    OnCancelSent?.Invoke(this, null);
                    BatchID = string.Empty;
                });
            }
        }
        #endregion

        #region Privates
        private bool isKitting;
        private bool isCancelling;
        private DateTime lastKitting;
        private DateTime lastCancelling;
        #endregion
    }
}
