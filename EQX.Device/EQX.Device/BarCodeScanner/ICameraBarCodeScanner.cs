using EQX.Core.Device.BarCodeScanner;

namespace EQX.Device.BarCodeScanner
{
    public interface ICameraBarCodeScanner : IBarCodeScanner
    {
        string Host { get; }
        string LastError { get; }
        bool IsOnline { get; }
        bool IsLive { get; }

        event EventHandler<BarcodeImage>? ImageReceived;
        event EventHandler<BarcodeReadResult>? ReadCompleted;
        event EventHandler? ConnectionChanged;

        bool Read(int timeoutMs, out string barcode);
        bool SetOnline(bool online);
        bool SetLive(bool live);
    }
}
