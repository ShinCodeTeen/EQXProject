#if INSIGHT_SDK || DATAMAN_SDK
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace EQX.Device.BarCodeScanner
{
    [SupportedOSPlatform("windows")]
    internal static class BarcodeImageConverter
    {
        public static BarcodeImage FromBitmap(Bitmap bitmap)
        {
            bool isGray8 = bitmap.PixelFormat == PixelFormat.Format8bppIndexed;
            PixelFormat format = isGray8 ? PixelFormat.Format8bppIndexed : PixelFormat.Format32bppArgb;
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, format);
            try
            {
                byte[] pixels = new byte[data.Stride * data.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                return new BarcodeImage(data.Width, data.Height, data.Stride, pixels, isGray8);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
    }
}
#endif
