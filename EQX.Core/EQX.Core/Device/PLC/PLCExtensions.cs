using System.Diagnostics;

namespace EQX.Core.Device.PLC
{
    public static class PLCExtensions
    {
        public static bool IsBitOn(this IPLC plc, string device)
        {
            return plc.ReadBit(device, out bool value) && value;
        }

        public static bool WaitBit(this IPLC plc, string device, bool expected, int timeoutMs, int pollMs = 10)
        {
            var timer = Stopwatch.StartNew();
            while (true)
            {
                if (plc.ReadBit(device, out bool value) == false) return false;
                if (value == expected) return true;
                if (timer.ElapsedMilliseconds >= timeoutMs) return false;

                Thread.Sleep(pollMs);
            }
        }

        public static bool ReadInt32(this IPLC plc, string device, out int value)
        {
            short[] words = new short[2];
            bool result = plc.ReadWords(device, words);
            value = result ? (ushort)words[0] | (words[1] << 16) : 0;
            return result;
        }

        public static bool WriteInt32(this IPLC plc, string device, int value)
        {
            return plc.WriteWords(device, new[] { (short)value, (short)(value >> 16) });
        }

        public static bool ReadFloat(this IPLC plc, string device, out float value)
        {
            bool result = plc.ReadInt32(device, out int bits);
            value = BitConverter.Int32BitsToSingle(bits);
            return result;
        }

        public static bool WriteFloat(this IPLC plc, string device, float value)
        {
            return plc.WriteInt32(device, BitConverter.SingleToInt32Bits(value));
        }
    }
}
