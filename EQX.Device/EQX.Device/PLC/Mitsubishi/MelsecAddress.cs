using System.Globalization;
using TOPENG_Device;

namespace EQX.Device.PLC.Mitsubishi
{
    public readonly record struct MelsecAddress(int NetworkNo, int StationNo, int DeviceType, int Number, bool IsBit)
    {
        public const int OwnNetworkNo = 0;
        public const int OwnStationNo = 255;

        private static readonly (string Prefix, MPLC.enumDeviceType Type, bool IsBit, bool IsHex, bool IsOwnStation)[] Devices =
        {
            ("LX", MPLC.enumDeviceType.X, true, true, true),
            ("LY", MPLC.enumDeviceType.Y, true, true, true),
            ("LB", MPLC.enumDeviceType.B, true, true, true),
            ("LW", MPLC.enumDeviceType.W, false, true, true),
            ("SB", MPLC.enumDeviceType.SpecialM, true, true, true),
            ("SW", MPLC.enumDeviceType.SpecialD, false, true, true),
            ("SM", MPLC.enumDeviceType.SpecialM, true, false, false),
            ("SD", MPLC.enumDeviceType.SpecialD, false, false, false),
            ("X", MPLC.enumDeviceType.X, true, true, false),
            ("Y", MPLC.enumDeviceType.Y, true, true, false),
            ("M", MPLC.enumDeviceType.M, true, false, false),
            ("L", MPLC.enumDeviceType.L, true, false, false),
            ("F", MPLC.enumDeviceType.F, true, false, false),
            ("B", MPLC.enumDeviceType.B, true, true, false),
            ("W", MPLC.enumDeviceType.W, false, true, false),
            ("D", MPLC.enumDeviceType.D, false, false, false),
            ("R", MPLC.enumDeviceType.R, false, false, false),
        };

        public static bool TryParse(string device, int networkNo, int stationNo, out MelsecAddress address)
        {
            string text = device.Trim().ToUpperInvariant();

            foreach (var entry in Devices)
            {
                if (text.Length > entry.Prefix.Length
                    && text.StartsWith(entry.Prefix, StringComparison.Ordinal)
                    && int.TryParse(text.AsSpan(entry.Prefix.Length), entry.IsHex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                {
                    address = entry.IsOwnStation
                        ? new MelsecAddress(OwnNetworkNo, OwnStationNo, (int)entry.Type, number, entry.IsBit)
                        : new MelsecAddress(networkNo, stationNo, (int)entry.Type, number, entry.IsBit);
                    return true;
                }
            }

            address = default;
            return false;
        }
    }
}
