using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace TOPENG_Device
{
    //미쓰비시 PLC용 Socket Class 추가
    public class classSOCKET
    {
        public Socket mSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        public classSOCKET()
        {
        }

        public bool Connected()
        {
            //mExceptionMessage = "";

            bool returnvalue = true;

            try
            {
                if (mSocket == null)
                {
                    returnvalue = false;
                }
                else
                {
                    returnvalue = mSocket.Connected;
                }
            }
            catch (System.Exception exception)
            {
                returnvalue = false;
            }

            return returnvalue;
        }  // public end

    }

    //MCCLinkIE Class 추가
    public class MCCLinkIE
    {
        //Private Declare Function mdopen Lib "MDFUNC32.DLL" (ByVal Chan As Short, ByVal Mode As Short, ByRef Path As Integer) As Short
        [DllImport("MDFUNC32.DLL", EntryPoint = "mdopen", CharSet = CharSet.Ansi, SetLastError = true, ExactSpelling = true)]
        public static extern short mdopen(short Chan, short Mode, ref int Path);

        //Private Declare Function mdclose Lib "MDFUNC32.DLL" (ByVal Path As Integer) As Short
        [DllImport("MDFUNC32.DLL", EntryPoint = "mdclose")]
        public static extern short mdclose(int Path);

        //Private Declare Function mdreceive Lib "MDFUNC32.DLL" (ByVal Path As Integer, ByVal Stno As Short, ByVal Devtyp As Short, ByVal Devno As Short, ByRef Size_Renamed As Short, ByRef Buf As Short) As Short
        [DllImport("MDFUNC32.DLL", EntryPoint = "mdreceive", CharSet = CharSet.Ansi, SetLastError = true, ExactSpelling = true)]
        public static extern short mdreceive(int Path, int Stno, int Devtyp, int Devno, ref int Size_Renamed, ref int Buf);

        //Private Declare Function mddevset Lib "MDFUNC32.DLL" (ByVal Path As Integer, ByVal Stno As Short, ByVal Devtyp As Short, ByVal Devno As Short) As Short
        [DllImport("MDFUNC32.DLL", EntryPoint = "mddevset", CharSet = CharSet.Ansi, SetLastError = true, ExactSpelling = true)]
        //public static extern short mddevset(out int  Path, out short Stno, out short Devtyp, out short Devno);
        public static extern short mddevset(int Path, int Stno, int Devtyp, int Devno);

        //Private Declare Function mddevrst Lib "MDFUNC32.DLL" (ByVal Path As Integer, ByVal Stno As Short, ByVal Devtyp As Short, ByVal Devno As Short) As Short
        [DllImport("MDFUNC32.DLL", EntryPoint = "mddevrst")]
        public static extern short mddevrst(int Path, int Stno, int Devtyp, int Devno);
        //public static extern short mddevrst(out int Path, out short Stno, out short Devtyp, out short Devno);

        //
        //
        //

        //Private Declare Function mdsendex Lib "MDFUNC32.DLL" (ByVal Path As Integer, ByVal netno As Integer, ByVal Stno As Integer, ByVal Devtyp As Integer, ByVal Devno As Integer, ByRef Size_Renamed As Integer, ByRef Buf As Integer) As Integer
        [DllImport("MDFUNC32.DLL", EntryPoint = "mdsendex")]
        public static extern int mdsendex(int Path, int netno, int Stno, int Devtyp, int Devno, ref int Size_Renamed, ref int Buf);

        //Private Declare Function mdreceiveex Lib "MDFUNC32.DLL" (ByVal Path As Integer, ByVal netno As Integer, ByVal Stno As Integer, ByVal Devtyp As Integer, ByVal Devno As Integer, ByRef Size_Renamed As Integer, ByRef Buf As Integer) As Integer
        [DllImport("MDFUNC32.DLL", EntryPoint = "mdreceiveex")]
        public static extern int mdreceiveex(int Path, int netno, int Stno, int Devtyp, int Devno, ref int Size_Renamed, ref int Buf);

        //
        //
        //
        public enum enumChannelType
        {
            MELSECNET_H_1 = 51,
            MELSECNET_H_2 = 52,
            MELSECNET_H_3 = 53,
            MELSECNET_H_4 = 54,
            //
            CC_LINK_1 = 81,
            CC_LINK_2 = 82,
            CC_LINK_3 = 83,
            CC_LINK_4 = 84,
            //
            CC_Link_IE_Controller_1 = 151,
            CC_Link_IE_Controller_2 = 152,
            CC_Link_IE_Controller_3 = 153,
            CC_Link_IE_Controller_4 = 154,
            //
            CC_Link_IE_Field_1 = 181,
            CC_Link_IE_Field_2 = 182,
            CC_Link_IE_Field_3 = 183,
            CC_Link_IE_Field_4 = 184,
        };

        //
        //
        //


        //
        //
        //
        public struct structDeviceType
        {
            public string DeviceTypeString;
            public int DeviceType;
        }
        //
        public static structDeviceType[] mDeviceTypeList = new structDeviceType[50];

        //
        //
        //
        public static bool mCCLinkIEUse = false;

        public static short mChannelType = (short)enumChannelType.CC_Link_IE_Controller_1;
        public static short mChannelMode = -1;
        public static int mChannelPath = 0;

        public static int mNetworkNo = 0;       //Remark. Setting
        public static int mStationNo = 255;     //Remark. Setting

        /// <summary>Nạp cấu hình mạng CC-Link IE (NetworkNo/StationNo/ChannelType/Mode) từ CimNetworkSettings do project gọi cung cấp, thay cho giá trị mặc định cứng ở trên. Gọi 1 lần lúc khởi động, trước khi mở kết nối.</summary>
        public static void Configure(CimNetworkSettings settings)
        {
            if (settings == null) return;

            mCCLinkIEUse = settings.UseCcLinkIE;
            mChannelType = (short)settings.ChannelType;
            mChannelMode = (short)settings.ChannelMode;
            mNetworkNo = settings.NetworkNo;
            mStationNo = settings.StationNo;
        }

        public static int mRDeviceType = (int)MPLC.enumDeviceType.B;
        public static int mRDeviceNo = 0;
        public static int mRDeviceNoLength = 4096;

        public static int mSDeviceType = (int)MPLC.enumDeviceType.B;
        public static int mSDeviceNo = 0;
        public static int mSDeviceNoLength = 0;
        //
        //
        //
        public static void Initial()
        {
            try
            {
                //
                //
                //
                mDeviceTypeList[0].DeviceTypeString = "X                 "; mDeviceTypeList[0].DeviceType = 1;
                mDeviceTypeList[1].DeviceTypeString = "Y                 "; mDeviceTypeList[1].DeviceType = 2;
                mDeviceTypeList[2].DeviceTypeString = "L                 "; mDeviceTypeList[2].DeviceType = 3;
                mDeviceTypeList[3].DeviceTypeString = "M                 "; mDeviceTypeList[3].DeviceType = 4;
                mDeviceTypeList[4].DeviceTypeString = "SB(Special M)     "; mDeviceTypeList[4].DeviceType = 5;
                mDeviceTypeList[5].DeviceTypeString = "F                 "; mDeviceTypeList[5].DeviceType = 6;
                mDeviceTypeList[6].DeviceTypeString = "TT                "; mDeviceTypeList[6].DeviceType = 7;
                mDeviceTypeList[7].DeviceTypeString = "TC                "; mDeviceTypeList[7].DeviceType = 8;
                mDeviceTypeList[8].DeviceTypeString = "TN                "; mDeviceTypeList[8].DeviceType = 11;
                mDeviceTypeList[9].DeviceTypeString = "CT                "; mDeviceTypeList[9].DeviceType = 9;
                mDeviceTypeList[10].DeviceTypeString = "CC               "; mDeviceTypeList[10].DeviceType = 10;
                mDeviceTypeList[11].DeviceTypeString = "CN               "; mDeviceTypeList[11].DeviceType = 12;
                mDeviceTypeList[12].DeviceTypeString = "STT              "; mDeviceTypeList[12].DeviceType = 26;
                mDeviceTypeList[13].DeviceTypeString = "STC              "; mDeviceTypeList[13].DeviceType = 27;
                mDeviceTypeList[14].DeviceTypeString = "STN              "; mDeviceTypeList[14].DeviceType = 35;
                mDeviceTypeList[15].DeviceTypeString = "D                "; mDeviceTypeList[15].DeviceType = 13;
                mDeviceTypeList[16].DeviceTypeString = "SW(Special D)    "; mDeviceTypeList[16].DeviceType = 14;
                mDeviceTypeList[17].DeviceTypeString = "A                "; mDeviceTypeList[17].DeviceType = 19;
                mDeviceTypeList[18].DeviceTypeString = "Z                "; mDeviceTypeList[18].DeviceType = 20;
                mDeviceTypeList[19].DeviceTypeString = "V                "; mDeviceTypeList[19].DeviceType = 21;
                mDeviceTypeList[20].DeviceTypeString = "R                "; mDeviceTypeList[20].DeviceType = 22;
                mDeviceTypeList[21].DeviceTypeString = "B                "; mDeviceTypeList[21].DeviceType = 23;
                mDeviceTypeList[22].DeviceTypeString = "W                "; mDeviceTypeList[22].DeviceType = 24;
                mDeviceTypeList[23].DeviceTypeString = "SB               "; mDeviceTypeList[23].DeviceType = 25;
                mDeviceTypeList[24].DeviceTypeString = "SW               "; mDeviceTypeList[24].DeviceType = 28;
                mDeviceTypeList[25].DeviceTypeString = "QV               "; mDeviceTypeList[25].DeviceType = 30;
                mDeviceTypeList[26].DeviceTypeString = "RWw              "; mDeviceTypeList[26].DeviceType = 36;
                mDeviceTypeList[27].DeviceTypeString = "RWr              "; mDeviceTypeList[27].DeviceType = 37;
                mDeviceTypeList[28].DeviceTypeString = "LZ               "; mDeviceTypeList[28].DeviceType = 38;
                mDeviceTypeList[29].DeviceTypeString = "RD               "; mDeviceTypeList[29].DeviceType = 39;
                mDeviceTypeList[30].DeviceTypeString = "LTT              "; mDeviceTypeList[30].DeviceType = 41;
                mDeviceTypeList[31].DeviceTypeString = "LTC              "; mDeviceTypeList[31].DeviceType = 42;
                mDeviceTypeList[32].DeviceTypeString = "LTN              "; mDeviceTypeList[32].DeviceType = 43;
                mDeviceTypeList[33].DeviceTypeString = "LCT              "; mDeviceTypeList[33].DeviceType = 44;
                mDeviceTypeList[34].DeviceTypeString = "LCC              "; mDeviceTypeList[34].DeviceType = 45;
                mDeviceTypeList[35].DeviceTypeString = "LCN              "; mDeviceTypeList[35].DeviceType = 46;
                mDeviceTypeList[36].DeviceTypeString = "LSTT             "; mDeviceTypeList[36].DeviceType = 47;
                mDeviceTypeList[37].DeviceTypeString = "LSTC             "; mDeviceTypeList[37].DeviceType = 48;
                mDeviceTypeList[38].DeviceTypeString = "LSTN             "; mDeviceTypeList[38].DeviceType = 49;
                mDeviceTypeList[39].DeviceTypeString = "Extended R       "; mDeviceTypeList[39].DeviceType = 22000;
                mDeviceTypeList[40].DeviceTypeString = "TM               "; mDeviceTypeList[40].DeviceType = 15;
                mDeviceTypeList[41].DeviceTypeString = "TS               "; mDeviceTypeList[41].DeviceType = 16;
                mDeviceTypeList[42].DeviceTypeString = "TS2              "; mDeviceTypeList[42].DeviceType = 16002;
                mDeviceTypeList[43].DeviceTypeString = "TS3              "; mDeviceTypeList[43].DeviceType = 16003;
                mDeviceTypeList[44].DeviceTypeString = "CM               "; mDeviceTypeList[44].DeviceType = 17;
                mDeviceTypeList[45].DeviceTypeString = "CS               "; mDeviceTypeList[45].DeviceType = 18;
                mDeviceTypeList[46].DeviceTypeString = "CS2              "; mDeviceTypeList[46].DeviceType = 18002;
                mDeviceTypeList[47].DeviceTypeString = "CS3              "; mDeviceTypeList[47].DeviceType = 18003;
                mDeviceTypeList[48].DeviceTypeString = "Own buffer memory"; mDeviceTypeList[48].DeviceType = 50;
                mDeviceTypeList[49].DeviceTypeString = "SEND/RECV        "; mDeviceTypeList[49].DeviceType = 101;
            }
            catch
            {
            }
        }

        //
        //
        //
        public static short Open()
        {
            short returnvalue = -1;

            try
            {
                returnvalue = mdopen(mChannelType, mChannelMode, ref mChannelPath);
            }
            catch
            {
            }

            return returnvalue;
        }

        public static int Receive_RDevice(int nDeviceType, bool bIsWriteAddres)
        {
            int returnvalue = 0;
            Stopwatch Time1 = new Stopwatch();
            Time1.Start();
            switch (nDeviceType)
            {
                case (int)MPLC.enumDeviceType.B://Bit
                    mRDeviceType = (int)MPLC.enumDeviceType.B;
                    if (bIsWriteAddres)
                    {
                        mRDeviceNo = MPLC.PLCWriteBaseAddress_B;
                        mRDeviceNoLength = MPLC.PLCWriteBaseAddressLength_B / 16;
                    }
                    else
                    {
                        mRDeviceNo = MPLC.PLCReadBaseAddress_B;
                        mRDeviceNoLength = MPLC.PLCReadBaseAddressLength_B / 16;
                    }
                    break;
                case (int)MPLC.enumDeviceType.W://Word
                    mRDeviceType = (int)MPLC.enumDeviceType.W;
                    if (bIsWriteAddres)
                    {
                        mRDeviceNo = MPLC.PLCWriteBaseAddress_W;
                        mRDeviceNoLength = MPLC.PLCWriteBaseAddressLength_W;
                    }
                    else
                    {
                        mRDeviceNo = MPLC.PLCReadBaseAddress_W;
                        mRDeviceNoLength = MPLC.PLCReadBaseAddressLength_W;
                    }
                    break;
            }

            try
            {
                if ((mRDeviceNoLength % 2) > 0)
                {
                    mRDeviceNoLength++;
                }

                //mRDeviceData = new short[mRDeviceNoLength];

                int[] iReciveData = new int[mRDeviceNoLength / 2];
                int iiReciveDataLength = mRDeviceNoLength * 2;

                returnvalue = mdreceiveex(mChannelPath, mNetworkNo, mStationNo, mRDeviceType, mRDeviceNo, ref iiReciveDataLength, ref iReciveData[0]);
                System.Threading.Thread.Sleep(1);  // 20.01.16 YHLEE
                                                    //Debug.WriteLine("Receive_RDevice\t" + nDeviceType + "\t" + iReciveData[0]);
                switch (nDeviceType)
                {
                    case (int)MPLC.enumDeviceType.B://Bit
                        if (bIsWriteAddres)
                        {
                            for (int i = 0; i < iReciveData.Length; i++)
                            {
                                string sHex = Convert.ToString(iReciveData[i], 16).ToUpper().PadLeft(8, '0');
                                MPLC.PLCWriteValue_B_AS_1WORD[0 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                                MPLC.PLCWriteValue_B_AS_1WORD[1 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
                            }
                        }
                        else
                        {
                            for (int i = 0; i < iReciveData.Length; i++)
                            {
                                string sHex = Convert.ToString(iReciveData[i], 16).ToUpper().PadLeft(8, '0');
                                MPLC.PLCReadValue_B_AS_1WORD[0 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                                MPLC.PLCReadValue_B_AS_1WORD[1 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
                            }
                        }
                        break;
                    case (int)MPLC.enumDeviceType.W://Word
                        if (bIsWriteAddres)
                        {
                            for (int i = 0; i < iReciveData.Length; i++)
                            {
                                string sHex = Convert.ToString(iReciveData[i], 16).ToUpper().PadLeft(8, '0');
                                MPLC.PLCWriteValue_W_AS_1WORD[0 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                                MPLC.PLCWriteValue_W_AS_1WORD[1 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
                            }
                        }
                        else
                        {
                            for (int i = 0; i < iReciveData.Length; i++)
                            {
                                string sHex = Convert.ToString(iReciveData[i], 16).ToUpper().PadLeft(8, '0');
                                MPLC.PLCReadValue_W_AS_1WORD[0 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                                MPLC.PLCReadValue_W_AS_1WORD[1 + (2 * i)] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
                            }
                        }
                        break;
                }
                //Convert
                switch (nDeviceType)
                {
                    case (int)MPLC.enumDeviceType.B://Bit
                        if (bIsWriteAddres)
                        {
                            //for (int i = 0; i < iReciveData.Length/*MPLC.PLCWriteBaseAddressLength_B*/; i++)
                            for (int i = 0; i < mRDeviceNoLength; i++)
                            {
                                for (int j = 0; j < 16; j++)
                                {
                                    //MPLC.PLCWriteValue_B[(j + (32 * i))] = (short)((MPLC.PLCWriteValue_B_AS_1WORD[0 + (2 * i)] >> j) & 0x00000001);
                                    //MPLC.PLCWriteValue_B[16 + (j + (32 * i))] = (short)((MPLC.PLCWriteValue_B_AS_1WORD[1 + (2 * i)] >> j) & 0x00000001);
                                    MPLC.PLCWriteValue_B[(j + (16 * i))] = (short)((MPLC.PLCWriteValue_B_AS_1WORD[i] >> j) & 0x00000001);
                                }
                            }
                        }
                        else
                        {
                            //for (int i = 0; i < iReciveData.Length/*MPLC.PLCReadBaseAddressLength_B*/; i++)
                            for (int i = 0; i < mRDeviceNoLength; i++)
                            {
                                for (int j = 0; j < 16; j++)
                                {
                                    //MPLC.PLCReadValue_B[(j + (32 * i))] = (short)((MPLC.PLCReadValue_B_AS_1WORD[0 + (2 * i)] >> j) & 0x00000001);
                                    //MPLC.PLCReadValue_B[16 + (j + (32 * i))] = (short)((MPLC.PLCReadValue_B_AS_1WORD[1 + (2 * i)] >> j) & 0x00000001);
                                    MPLC.PLCReadValue_B[(j + (16 * i))] = (short)((MPLC.PLCReadValue_B_AS_1WORD[i] >> j) & 0x00000001);
                                }
                            }
                        }
                        break;
                    case (int)MPLC.enumDeviceType.W://Word
                        if (bIsWriteAddres)
                        {
                            for (int i = 0; i < mRDeviceNoLength; i++)
                                MPLC.PLCWriteValue_W[i] = MPLC.PLCWriteValue_W_AS_1WORD[i];
                        }
                        else
                        {
                            for (int i = 0; i < mRDeviceNoLength; i++)
                                MPLC.PLCReadValue_W[i] = MPLC.PLCReadValue_W_AS_1WORD[i];
                        }
                        break;
                }
            }
            catch
            {
            }
            Time1.Stop();
            //Debug.WriteLine("Data Read Time\t" + Time1.ElapsedMilliseconds);
            return returnvalue;
        }

        public static int Send_SDevice(int nDeviceType, bool bIsReadAddress)
        {
            int returnvalue = 0;
            Stopwatch Time1 = new Stopwatch();
            Time1.Start();
            switch (nDeviceType)
            {
                case (int)MPLC.enumDeviceType.B://Bit
                    mSDeviceType = nDeviceType;
                    if (bIsReadAddress)
                    {
                        mSDeviceNo = MPLC.PLCReadBaseAddress_B;
                        mSDeviceNoLength = MPLC.PLCReadBaseAddressLength_B / 16;
                    }
                    else
                    {
                        mSDeviceNo = MPLC.PLCWriteBaseAddress_B;
                        mSDeviceNoLength = MPLC.PLCWriteBaseAddressLength_B / 16;
                    }
                    break;
                case (int)MPLC.enumDeviceType.W://Word
                    mSDeviceType = nDeviceType;
                    if (bIsReadAddress)
                    {
                        mSDeviceNo = MPLC.PLCReadBaseAddress_W;
                        mSDeviceNoLength = MPLC.PLCReadBaseAddressLength_W;
                    }
                    else
                    {
                        mSDeviceNo = MPLC.PLCWriteBaseAddress_W;
                        mSDeviceNoLength = MPLC.PLCWriteBaseAddressLength_W;
                    }
                    break;
            }

            try
            {
                int iSendLength_B;
                int[] iSendData_B;
                int[] iSendData_W;
                int iSendLength_W;

                short[] tempPLCWriteValue_B = new short[MPLC.PLCWriteBaseAddressLength_B / 16];

                switch (nDeviceType)
                {
                    case (int)MPLC.enumDeviceType.B://Bit
                        iSendData_B = new int[mSDeviceNoLength / 2]; // short -> int
                        iSendLength_B = mSDeviceNoLength * 2;

                        // 231108 srkim - Convert
                        for (int i = 0; i < mSDeviceNoLength; i++)    //2Word씩 변환?
                        {
                            for (int j = 0; j < 16; j++)
                            {
                                tempPLCWriteValue_B[i] += (short)(MPLC.PLCWriteValue_B[(j + (16 * i))] << j);
                                //tempPLCWriteValue_B[2 * i +1] += (short)(MPLC.PLCWriteValue_B[(16 + j + (32 * i))] << j);
                                //MPLC.PLCWriteValue_B[(j + (32 * i))] = (short)((MPLC.PLCWriteValue_B_AS_1WORD[0 + (2 * i)] >> j) & 0x00000001);
                                //MPLC.PLCWriteValue_B[16 + (j + (32 * i))] = (short)((MPLC.PLCWriteValue_B_AS_1WORD[1 + (2 * i)] >> j) & 0x00000001);
                            }
                            MPLC.PLCWriteValue_B_AS_1WORD_FromPCRead[i] = tempPLCWriteValue_B[i];
                        }

                        for (int i = 0; i < iSendData_B.Length; i++)
                        {
                            string sV = Convert.ToString(MPLC.PLCWriteValue_B_AS_1WORD_FromPCRead[1 + (2 * i)], 16).PadLeft(4, '0') + Convert.ToString(MPLC.PLCWriteValue_B_AS_1WORD_FromPCRead[0 + (2 * i)], 16).PadLeft(4, '0');
                            int iV = Convert.ToInt32(sV, 16);

                            iSendData_B[i] = iV;
                        }

                        returnvalue = mdsendex(mChannelPath, mNetworkNo, mStationNo, mSDeviceType, mSDeviceNo, ref iSendLength_B, ref iSendData_B[0]);
                        System.Threading.Thread.Sleep(1);  // 20.01.16 YHLEE
                                                            //Debug.WriteLine("Send_SDevice\t" + nDeviceType + "\tBIT\t" + iSendData_B[0]);
                        break;

                    case (int)MPLC.enumDeviceType.W://Word
                        iSendData_W = new int[mSDeviceNoLength / 2]; // short -> int
                        iSendLength_W = mSDeviceNoLength * 2;

                        // 231108 srkim - Convert
                        for (int i = 0; i < mSDeviceNoLength; i++)
                        {
                            MPLC.PLCWriteValue_W_AS_1WORD_FromPCRead[i] = MPLC.PLCWriteValue_W[i];
                        }
                        for (int i = 0; i < mSDeviceNoLength/2; i++)
                        {
                            string sV = Convert.ToString(MPLC.PLCWriteValue_W_AS_1WORD_FromPCRead[1 + (2 * i)], 16).PadLeft(4, '0') + Convert.ToString(MPLC.PLCWriteValue_W_AS_1WORD_FromPCRead[0 + (2 * i)], 16).PadLeft(4, '0');
                            int iV = Convert.ToInt32(sV, 16);

                            iSendData_W[i] = iV;
                        }

                        returnvalue = mdsendex(mChannelPath, mNetworkNo, mStationNo, mSDeviceType, mSDeviceNo, ref iSendLength_W, ref iSendData_W[0]);
                        System.Threading.Thread.Sleep(1);  // 20.01.16 YHLEE
                                                            //Debug.WriteLine("Send_SDevice\t" + nDeviceType + "WORD\t" + Convert.ToByte(iSendData_W[0]));
                        break;
                }
            }
            catch
            {
            }
            Time1.Stop();
            //Debug.WriteLine("Send_SDevice\t" + nDeviceType + "\tCount\t" + strData);
            return returnvalue;
        }

        /// <summary>
        /// Local이 보낸 Word Write 영역(PLCWriteBaseAddress_W)을 CCIE 네트워크에서 그대로 다시 읽어와
        /// MPLC.PLCWriteValue_W_Echo에 저장. 송신 버퍼(PLCWriteValue_W)는 건드리지 않음 —
        /// WriteWords가 다음 값을 송신 버퍼에 쌓는 동안에도 이 echo 읽기가 안전하게 병행될 수 있도록 별도 버퍼 사용.
        /// </summary>
        public static int Receive_WriteWordEcho()
        {
            int returnvalue = 0;
            try
            {
                int deviceNo = MPLC.PLCWriteBaseAddress_W;
                int deviceNoLength = MPLC.PLCWriteBaseAddressLength_W;
                if ((deviceNoLength % 2) > 0)
                {
                    deviceNoLength++;
                }

                int[] iReceiveData = new int[deviceNoLength / 2];
                int iReceiveDataLength = deviceNoLength * 2;

                returnvalue = mdreceiveex(mChannelPath, mNetworkNo, mStationNo, (int)MPLC.enumDeviceType.W, deviceNo, ref iReceiveDataLength, ref iReceiveData[0]);
                System.Threading.Thread.Sleep(1);

                var echo = MPLC.PLCWriteValue_W_Echo;
                for (int i = 0; i < iReceiveData.Length; i++)
                {
                    string sHex = Convert.ToString(iReceiveData[i], 16).ToUpper().PadLeft(8, '0');
                    int idxLow = 2 * i;
                    int idxHigh = 2 * i + 1;
                    if (idxLow < echo.Length) echo[idxLow] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                    if (idxHigh < echo.Length) echo[idxHigh] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
                }
            }
            catch
            {
            }
            return returnvalue;
        }

        /// <summary>
        /// Đọc lại 1 lần vùng Word Write (PLCWriteBaseAddress_W) đang có trên CC-Link IE và nạp vào
        /// MPLC.PLCWriteValue_W_AS_1WORD và MPLC.PLCWriteValue_W (buffer gửi), để lần PLCWrite W đầu tiên
        /// sau khi mở chương trình không ghi đè vùng nhớ về 0 (tương tự MCCLinkIEWords.MCCLinkIERead(isInit)).
        /// Gọi sau khi Open() thành công, TRƯỚC khi vòng ghi định kỳ chạy. Đọc lỗi (returnvalue != 0) thì giữ nguyên buffer.
        /// </summary>
        public static int Receive_WriteWordInit()
        {
            int returnvalue = -1;
            try
            {
                int deviceNo = MPLC.PLCWriteBaseAddress_W;
                int deviceNoLength = MPLC.PLCWriteBaseAddressLength_W;
                if ((deviceNoLength % 2) > 0)
                {
                    deviceNoLength++;
                }

                int[] iReceiveData = new int[deviceNoLength / 2];
                int iReceiveDataLength = deviceNoLength * 2;

                returnvalue = mdreceiveex(mChannelPath, mNetworkNo, mStationNo, (int)MPLC.enumDeviceType.W, deviceNo, ref iReceiveDataLength, ref iReceiveData[0]);
                System.Threading.Thread.Sleep(1);
                if (returnvalue != 0)
                {
                    return returnvalue;
                }

                var readBack = MPLC.PLCWriteValue_W_AS_1WORD;
                for (int i = 0; i < iReceiveData.Length; i++)
                {
                    string sHex = Convert.ToString(iReceiveData[i], 16).ToUpper().PadLeft(8, '0');
                    int idxLow = 2 * i;
                    int idxHigh = 2 * i + 1;
                    if (idxLow < readBack.Length) readBack[idxLow] = (short)Convert.ToInt32(sHex.Substring(4, 4), 16);
                    if (idxHigh < readBack.Length) readBack[idxHigh] = (short)Convert.ToInt32(sHex.Substring(0, 4), 16);
                }

                Array.Copy(readBack, MPLC.PLCWriteValue_W, Math.Min(readBack.Length, MPLC.PLCWriteValue_W.Length));
            }
            catch
            {
            }
            return returnvalue;
        }

    }  // class end

    //MPLC Class 추가
    public class MPLC
    {
        //==========
        public static string mExceptionMessage = "";

        public static int PLCReadBaseAddress = 20000;
        public static int PLCReadBaseAddressLength = 2048;

        public static int PLCReadBaseAddress_B = 0x1000;    //Local에서 읽어야할 주소
        public static int PLCReadBaseAddress_W = 0xD000;
        public static int PLCReadBaseAddressLength_B = 0x1FFF+1;//4096;
        public static int PLCReadBaseAddressLength_W = 0x12FFF+1;//24576;//4096;
        public static short[] PLCReadValue_B_AS_1WORD = new short[PLCReadBaseAddressLength_B / 16];//1WORD단위로 Read
        public static short[] PLCReadValue_W_AS_1WORD = new short[PLCReadBaseAddressLength_W];//1WORD단위로 Read
        public static short[] PLCReadValue_B = new short[PLCReadBaseAddressLength_B];
        public static short[] PLCReadValue_W = new short[PLCReadBaseAddressLength_W];

        public enum enumDeviceType
        {
            X = 1,
            Y = 2,
            L = 3,
            M = 4,
            SpecialM = 5,
            F = 6,
            TT = 7,
            TC = 8,
            TN = 11,
            CT = 9,
            CC = 10,
            CN = 12,
            STT = 26,
            STC = 27,
            STN = 35,
            D = 13,
            SpecialD = 14,
            A = 19,
            Z = 20,
            V = 21,
            R = 22,
            B = 23,
            W = 24,
            SB = 25,
            SW = 28,
            QV = 30,
            RWw = 36,
            RWr = 37,
            LZ = 38,
            RD = 39,
            LTT = 41,
            LTC = 42,
            LTN = 43,
            LCT = 44,
            LCC = 45,
            LCN = 46,
            LSTT = 47,
            LSTC = 48,
            LSTN = 49,
            ExtendedR = 22000,
            TM = 15,
            TS = 16,
            TS2 = 16002,
            TS3 = 16003,
            CM = 17,
            CS = 18,
            CS2 = 18002,
            CS3 = 18003,
            OwnBufferMemory = 50,
            SendReceive = 101,
        }

        public static int PLCWriteBaseAddress_B = 0x0000;   //Local에서 Write하는 주소
        public static int PLCWriteBaseAddress_W = 0x0000;

        public static int PLCWriteBaseAddressLength_B = 0x0FFF+1;//4096;//128;
        public static int PLCWriteBaseAddressLength_W = 0xCFFF+1;//53248;//1024;
        //PLC Write 영역 쓸 값
        public static short[] PLCWriteValue_B_AS_1WORD_FromPCRead = new short[PLCWriteBaseAddressLength_B / 16];//1WORD단위로 Write.
        public static short[] PLCWriteValue_W_AS_1WORD_FromPCRead = new short[PLCWriteBaseAddressLength_W];//1WORD단위로 Write
        //PLC Write 영역 읽어온 값
        public static short[] PLCWriteValue_B_AS_1WORD = new short[PLCWriteBaseAddressLength_B / 16];//1WORD단위로 Write
        public static short[] PLCWriteValue_W_AS_1WORD = new short[PLCWriteBaseAddressLength_W];//1WORD단위로 Write
        //PLC Write 영역 Update할 값
        public static short[] PLCWriteValue_B = new short[PLCWriteBaseAddressLength_B];
        public static short[] PLCWriteValue_W = new short[PLCWriteBaseAddressLength_W];
        /// <summary>PLCWriteValue_W(송신 버퍼)를 실제 CCIE 네트워크에서 그대로 다시 읽어와 확인하는 echo 버퍼.
        /// 송신 버퍼와 분리된 이유: Receive_WriteWordEcho가 이 배열만 갱신하므로, echo 확인 중에도
        /// 다음 WriteWords 호출이 송신 버퍼(PLCWriteValue_W)에 안전하게 새 값을 쌓을 수 있음.</summary>
        public static short[] PLCWriteValue_W_Echo = new short[PLCWriteBaseAddressLength_W];

        /// <summary>
        /// Nạp cấu hình vùng nhớ Bit/Word (base address + length) từ CimNetworkSettings do project gọi cung cấp,
        /// thay cho giá trị mặc định cứng khai báo ở trên, và cấp lại toàn bộ buffer theo Length mới.
        /// Gọi 1 lần lúc khởi động, TRƯỚC khi bất kỳ Read/Write PLC nào chạy — cấp lại buffer sau khi đã đọc/viết dữ liệu sẽ làm mất dữ liệu đang giữ.
        /// </summary>
        public static void Configure(CimNetworkSettings settings)
        {
            if (settings == null) return;

            PLCReadBaseAddress = settings.LegacyReadBaseAddress;
            PLCReadBaseAddressLength = settings.LegacyReadBaseAddressLength;

            PLCReadBaseAddress_B = settings.ReadBaseAddress_B;
            PLCReadBaseAddress_W = settings.ReadBaseAddress_W;
            PLCReadBaseAddressLength_B = settings.ReadLength_B;
            PLCReadBaseAddressLength_W = settings.ReadLength_W;

            PLCWriteBaseAddress_B = settings.WriteBaseAddress_B;
            PLCWriteBaseAddress_W = settings.WriteBaseAddress_W;
            PLCWriteBaseAddressLength_B = settings.WriteLength_B;
            PLCWriteBaseAddressLength_W = settings.WriteLength_W;

            PLCReadValue_B_AS_1WORD = new short[PLCReadBaseAddressLength_B / 16];
            PLCReadValue_W_AS_1WORD = new short[PLCReadBaseAddressLength_W];
            PLCReadValue_B = new short[PLCReadBaseAddressLength_B];
            PLCReadValue_W = new short[PLCReadBaseAddressLength_W];

            PLCWriteValue_B_AS_1WORD_FromPCRead = new short[PLCWriteBaseAddressLength_B / 16];
            PLCWriteValue_W_AS_1WORD_FromPCRead = new short[PLCWriteBaseAddressLength_W];
            PLCWriteValue_B_AS_1WORD = new short[PLCWriteBaseAddressLength_B / 16];
            PLCWriteValue_W_AS_1WORD = new short[PLCWriteBaseAddressLength_W];
            PLCWriteValue_B = new short[PLCWriteBaseAddressLength_B];
            PLCWriteValue_W = new short[PLCWriteBaseAddressLength_W];
            PLCWriteValue_W_Echo = new short[PLCWriteBaseAddressLength_W];
        }

        public static classSOCKET mSOCKET = new classSOCKET();

        //====================================================================================================
        public static void PLCRead(bool pNoteBookMode, int plcIndex, int nDeviceType, bool bIsWriteAddres)
        {
            mExceptionMessage = "";

            if ((pNoteBookMode == true) || (MPLC.mSOCKET.Connected() == false && MCCLinkIE.mCCLinkIEUse == false))
            {
                return;
            }

            if (MCCLinkIE.mCCLinkIEUse == true)  // 20.01.09 YHLEE
            {
                {
                    if (MCCLinkIE.Receive_RDevice(nDeviceType, bIsWriteAddres) == -6672)
                    {
                        MCCLinkIE.Open();
                    }
                }
                return;
            }
            else
            {
                if (MPLC.mSOCKET.Connected() == false && MCCLinkIE.mCCLinkIEUse == false)
                {
                    return;
                }

            }
        }

        public static void PLCWrite(bool pNoteBookMode, int plcIndex, int nDeviceType, bool bIsReadAddress)
        {
            mExceptionMessage = "";

            if ((pNoteBookMode == true) || (MPLC.mSOCKET.Connected() == false && MCCLinkIE.mCCLinkIEUse == false))
            {
                return;
            }

            if (MCCLinkIE.mCCLinkIEUse == true)
            {
                MCCLinkIE.Send_SDevice(nDeviceType, bIsReadAddress);
                return;
            }
            else
            {
                if (MPLC.mSOCKET.Connected() == false && MCCLinkIE.mCCLinkIEUse == false)
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Word Write 영역(PLCWriteValue_W)을 CCIE 네트워크에서 다시 읽어와 PLCWriteValue_W_Echo에 반영.
        /// CIMAliveTask의 백그라운드 tick에서 주기적으로 호출 — CIMAddressMap.WriteWords가 이 echo 버퍼를 폴링하여
        /// 방금 쓴 값이 실제로 CCIE에 반영됐는지 확인하는 데 사용.
        /// </summary>
        public static void PLCReadWriteEcho()
        {
            if (MPLC.mSOCKET.Connected() == false && MCCLinkIE.mCCLinkIEUse == false)
            {
                return;
            }

            if (MCCLinkIE.mCCLinkIEUse == true)
            {
                MCCLinkIE.Receive_WriteWordEcho();
            }
        }

    }
}
