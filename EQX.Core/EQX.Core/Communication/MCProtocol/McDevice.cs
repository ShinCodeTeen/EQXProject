using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EQX.Core.Communication.MCProtocol
{
    public class McDevice
    {
        public string Name { get; }
        public byte Code { get; }
        public bool IsHexAddress { get; }

        private McDevice(string name, byte code, bool isHexAddress)
        {
            Name = name;
            Code = code;
            IsHexAddress = isHexAddress;
        }

        // Device codes for the Mitsubishi MC protocol (SLMP), QnA-compatible 3E frame, binary communication.
        // Covers both the R-series (iQ-R) and Q-series PLCs described in the communication guide.
        private static readonly McDevice[] All =
        {
            new("SM", 0x91, false),
            new("SD", 0xA9, false),
            new("X",  0x9C, true),
            new("Y",  0x9D, true),
            new("M",  0x90, false),
            new("L",  0x92, false),
            new("F",  0x93, false),
            new("V",  0x94, false),
            new("B",  0xA0, true),
            new("D",  0xA8, false),
            new("W",  0xB4, true),
            new("TS", 0xC1, false),
            new("TC", 0xC0, false),
            new("TN", 0xC2, false),
            new("CS", 0xC4, false),
            new("CC", 0xC3, false),
            new("CN", 0xC5, false),
            new("SB", 0xA1, true),
            new("SW", 0xB5, true),
            new("R",  0xAF, false),
            new("ZR", 0xB0, true),
        };

        public static bool TryParse(string address, out McDevice device, out int number)
        {
            device = null!;
            number = 0;
            if (string.IsNullOrWhiteSpace(address))
                return false;

            address = address.Trim().ToUpperInvariant();

            var match = All
                .Where(d => address.StartsWith(d.Name, StringComparison.Ordinal))
                .OrderByDescending(d => d.Name.Length)
                .FirstOrDefault();

            if (match is null)
                return false;

            string numberPart = address[match.Name.Length..];
            if (numberPart.Length == 0)
                return false;

            try
            {
                number = Convert.ToInt32(numberPart, match.IsHexAddress ? 16 : 10);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
            {
                return false;
            }

            device = match;
            return true;
        }
    }
}
