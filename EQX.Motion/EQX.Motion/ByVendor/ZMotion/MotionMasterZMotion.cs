using cszmcaux;
using System.Diagnostics;
using System.Threading;

namespace EQX.Motion.ByVendor.ZMotion
{
    public class MotionMasterZMotion : MotionMasterBase
    {
        /// <summary>1 = COM, 2 = ETH, 4 = PCI, 5 = LOCAL (XPCIE / MotionRT).</summary>
        public int ConnectType { get; set; } = 5;

        /// <summary>COM port / IP / "local". LOCAL matches ZMotion5 (lowercase).</summary>
        public string ConnectString { get; set; } = "local";

        public uint ConnectTimeoutMs { get; set; } = 1000;

        public bool InitEtherCAT { get; set; }

        public int EtherCATInitTimeoutMs { get; set; } = 15000;

        public uint SlotNumber { get; set; }

        public IntPtr CardID { get; set; } = new IntPtr();
        public override bool IsConnected { get; protected set; }

        public override bool Connect()
        {
            // Match ZMotion: ETH→OpenEth, COM→OpenCom, LOCAL→FastOpen(5,"local").
            int result = OpenController(out IntPtr cardid);
            CardID = cardid;
            if (result != 0 || CardID == IntPtr.Zero)
            {
                CardID = IntPtr.Zero;
                IsConnected = false;
                OnPropertyChanged(nameof(IsConnected));
                return false;
            }

            if (InitEtherCAT && InitEtherCATBus() == false)
            {
                zmcaux.ZAux_Close(CardID);
                CardID = IntPtr.Zero;
                IsConnected = false;
                OnPropertyChanged(nameof(IsConnected));
                return false;
            }

            IsConnected = true;
            OnPropertyChanged(nameof(IsConnected));
            return true;
        }

        /// <summary>
        /// Opens the controller the same way as ZMotion5 MainWindow.BtnConnect_Click.
        /// ConnectType: 1 = COM, 2 = ETH, 4 = PCI, 5 = LOCAL (XPCIE / MotionRT).
        /// </summary>
        private int OpenController(out IntPtr handle)
        {
            handle = IntPtr.Zero;
            var param = string.IsNullOrWhiteSpace(ConnectString) ? string.Empty : ConnectString.Trim();

            switch (ConnectType)
            {
                case 2: // Ethernet
                    return zmcaux.ZAux_OpenEth(param, out handle);

                case 1: // COM
                    if (!uint.TryParse(param, out uint comId))
                    {
                        return -1;
                    }
                    return zmcaux.ZAux_OpenCom(comId, out handle);

                case 5: // XPCIE1032H / MotionRT710 LOCAL
                    // ZMotion5 uses lowercase "local", not "LOCAL1".
                    var localName = string.IsNullOrWhiteSpace(param) ||
                                    param.Equals("LOCAL1", StringComparison.OrdinalIgnoreCase)
                        ? "local"
                        : param;
                    return zmcaux.ZAux_FastOpen(5, localName, ConnectTimeoutMs, out handle);

                default:
                    return zmcaux.ZAux_FastOpen(ConnectType, param, ConnectTimeoutMs, out handle);
            }
        }

        public override bool Disconnect()
        {
            if (InitEtherCAT && CardID != IntPtr.Zero)
            {
                zmcaux.ZAux_Direct_SetWdog(CardID, false);
            }

            zmcaux.ZAux_Close(CardID);
            CardID = IntPtr.Zero;
            IsConnected = false;
            OnPropertyChanged(nameof(IsConnected));
            return true;
        }

        private bool InitEtherCATBus()
        {
            int result = zmcaux.ZAux_BusCmd_InitBus(CardID);
            if (result != 0)
            {
                return false;
            }

            int status = 0;
            var timeout = EtherCATInitTimeoutMs > 0 ? EtherCATInitTimeoutMs : 15000;
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeout)
            {
                zmcaux.ZAux_BusCmd_GetInitStatus(CardID, ref status);
                if (status == 1)
                {
                    break;
                }

                Thread.Sleep(100);
            }

            if (status != 1)
            {
                return false;
            }

            zmcaux.ZAux_BusCmd_SlotStart(CardID, SlotNumber);
            zmcaux.ZAux_Direct_SetWdog(CardID, true);
            return true;
        }
    }
}
