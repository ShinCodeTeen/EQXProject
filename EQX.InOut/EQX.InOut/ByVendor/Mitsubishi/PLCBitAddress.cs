namespace EQX.InOut
{
    public static class PLCBitAddress
    {
        private static readonly string[] HexDevices = { "X", "Y", "B", "SB", "LB", "LX", "LY" };

        public static string Format(string deviceCode, int number)
        {
            return HexDevices.Contains(deviceCode) ? $"{deviceCode}{number:X}" : $"{deviceCode}{number}";
        }

        public static int PinCount<TEnum>() where TEnum : Enum
        {
            return Enum.GetValues(typeof(TEnum)).Cast<object>().Select(Convert.ToInt32).DefaultIfEmpty(-1).Max() + 1;
        }
    }
}
