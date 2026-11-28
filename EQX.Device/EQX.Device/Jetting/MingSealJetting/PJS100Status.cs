namespace EQX.Device.Jetting
{
    public class PJS100Status
    {
        public PJS100SystemState SystemState { get; set; }
        public ushort FaultCode { get; set; }
        public bool IsIdle => SystemState == PJS100SystemState.Idle;
        public bool IsRunning => SystemState == PJS100SystemState.Running;
        public bool IsFault => SystemState == PJS100SystemState.Fault;
        public bool IsCalibration => SystemState == PJS100SystemState.Calibration;
        public bool IsParameterSetting => SystemState == PJS100SystemState.ParameterSetting;
        public bool IsMaintenanceRequired => SystemState == PJS100SystemState.MaintenanceRequired;
    }
}
