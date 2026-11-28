namespace EQX.Device.BarCodeScanner
{
    public record BarcodeReadResult(int Id, bool IsOk, string Barcode, DateTime Time);
}
