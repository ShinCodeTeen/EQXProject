namespace EQX.Device.BarCodeScanner.InSight
{
    public record InSightTuneResult(bool IsSuccess, float Value, IReadOnlyList<InSightTuneStep> Steps, string Message);
}
