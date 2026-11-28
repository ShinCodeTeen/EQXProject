using TOPENG_Device;

namespace EQX.Core.Communication.CIM
{
    public static class CCLinkIEHelper
    {
        public static void WriteWords(int startAddress, int length, short[] buffer)
        {
            int[] iSendData_W = new int[length / 2]; // short -> int
            int iSendLength_W = length * 2;

            for (int i = 0; i < length / 2; i++)
            {
                short left = 0;
                short right = 0;

                if ((0 + (2 * i) > buffer.Length - 1)) right = 0;
                else
                {
                    right = buffer[0 + (2 * i)];
                }

                if ((1 + (2 * i) > buffer.Length - 1)) left = 0;
                else
                {
                    left = buffer[1 + (2 * i)];
                }

                string sV = Convert.ToString(left, 16).PadLeft(4, '0') + Convert.ToString(right, 16).PadLeft(4, '0');
                int iV = Convert.ToInt32(sV, 16);

                iSendData_W[i] = iV;
            }

            MCCLinkIE.mdsendex(MCCLinkIE.mChannelPath, MCCLinkIE.mNetworkNo, MCCLinkIE.mStationNo, 24, startAddress, ref iSendLength_W, ref iSendData_W[0]);
        }

        public static void SetBit(int address, bool value)
        {
            if (value)
            {
                MCCLinkIE.mddevset(MCCLinkIE.mChannelPath, MCCLinkIE.mStationNo, 23, address);
            }
            else
            {
                MCCLinkIE.mddevrst(MCCLinkIE.mChannelPath, MCCLinkIE.mStationNo, 23, address);
            }
        }

        public static bool ReadCCIEBit(int address)
        {
            int buff = 0;
            int size = 1;
            int startAddress = address - address % 8;
            MCCLinkIE.mdreceive(MCCLinkIE.mChannelPath, MCCLinkIE.mStationNo, 23, startAddress, ref size, ref buff);
            return (buff & (0x01 << (address % 8))) > 0;
        }

        public static short[] ReadWords(int startAddress, int length)
        {
            int[] iReciveData = new int[length / 2];
            int iiReciveDataLength = length * 2;

            short[] buffer = new short[length];

            MCCLinkIE.mdreceiveex(MCCLinkIE.mChannelPath, MCCLinkIE.mNetworkNo, MCCLinkIE.mStationNo, 24, startAddress, ref iiReciveDataLength, ref iReciveData[0]);

            for (int i = 0; i < iReciveData.Length; i++)
            {
                if (0 + (2 * i) >= length - 1) continue;
                string sHex = Convert.ToString(iReciveData[i], 16).ToUpper().PadLeft(8, '0');
                buffer[0 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);

                if (1 + (2 * i) >= length - 1) continue;
                buffer[1 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
            }

            return buffer;
        }
    }
}
