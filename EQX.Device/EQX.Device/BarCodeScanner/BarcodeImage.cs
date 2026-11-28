namespace EQX.Device.BarCodeScanner
{
    public record BarcodeImage(int Width, int Height, int Stride, byte[] Pixels, bool IsGray8);
}
