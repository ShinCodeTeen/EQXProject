using System;
using System.Threading.Tasks;
using TOPENG_Device;

namespace EQX.Core.Communication.CIM
{
    public class MCCLinkIEWords
    {
        private int _baseAddress;
        private int _maxLength;

        private object objLock = new object();

        private CancellationTokenSource tokenSource;

        private short[] PLCWriteValue_W { get; }
        private short[] PLCReadValue_W { get; }

        public MCCLinkIEWords(int baseAddress, int maxLength)
        {
            _baseAddress = baseAddress;
            _maxLength = maxLength;

            PLCWriteValue_W = new short[_maxLength];
            PLCReadValue_W = new short[_maxLength];

            MCCLinkIERead(true);

            tokenSource = new CancellationTokenSource();
            Task.Factory.StartNew(async () =>
            {
                while (true)
                {
                    await OnDataUpdateTick();
                    await Task.Delay(10);
                }
            }, tokenSource.Token);

        }

        private async Task OnDataUpdateTick()
        {
            MCCLinkIERead();
            await Task.Delay(10);
            MCCLinkIEWrite();
        }

        private void MCCLinkIERead(bool isInit = false)
        {
            int[] iReciveData = new int[_maxLength / 2];
            int iiReciveDataLength = _maxLength * 2;
#if !SIMULATION
            MCCLinkIE.mdreceiveex(MCCLinkIE.mChannelPath, MCCLinkIE.mNetworkNo, MCCLinkIE.mStationNo, (int)MPLC.enumDeviceType.W, _baseAddress, ref iiReciveDataLength, ref iReciveData[0]);
            for (int i = 0; i < iReciveData.Length; i++)
            {
                string sHex = Convert.ToString(iReciveData[i], 16).ToUpper().PadLeft(8, '0');
                PLCReadValue_W[0 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                PLCReadValue_W[1 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
            }

            if (isInit)
            {
                for (int i = 0; i < PLCReadValue_W.Length; i++)
                {
                    PLCWriteValue_W[i] = PLCReadValue_W[i];
                }
            }
#endif
        }

        private void MCCLinkIEWrite()
        {
            int[] iSendData_W = new int[_maxLength / 2]; // short -> int
            int iSendLength_W = _maxLength * 2;

            for (int i = 0; i < _maxLength / 2; i++)
            {
                string sV = Convert.ToString(PLCWriteValue_W[1 + (2 * i)], 16).PadLeft(4, '0') + Convert.ToString(PLCWriteValue_W[0 + (2 * i)], 16).PadLeft(4, '0');
                int iV = Convert.ToInt32(sV, 16);

                iSendData_W[i] = iV;
            }

            MCCLinkIE.mdsendex(MCCLinkIE.mChannelPath, MCCLinkIE.mNetworkNo, MCCLinkIE.mStationNo, (int)MPLC.enumDeviceType.W, _baseAddress, ref iSendLength_W, ref iSendData_W[0]);
        }

        public void WriteWords(int address, int lengthWords, short[] data)
        {
            lock (objLock)
            {
                if (address < _baseAddress || address > _baseAddress + _maxLength) return;

                int maxLen = PLCWriteValue_W.Length;
                for (int i = 0; i < lengthWords && (address - _baseAddress + i) < maxLen && i < data.Length; i++)
                    PLCWriteValue_W[address - _baseAddress + i] = data[i];
            }
        }

        public short[] ReadWords(int address, int lengthWords)
        {
            if (address < _baseAddress || address > _baseAddress + _maxLength) return new short[_maxLength];

            short[] buffer = new short[lengthWords];

            var src = PLCReadValue_W;
            int maxLen = src.Length;
            for (int i = 0; i < lengthWords && (address - _baseAddress + i) < maxLen; i++)
                buffer[i] = src[address - _baseAddress + i];

            return buffer;
        }
    }
}
