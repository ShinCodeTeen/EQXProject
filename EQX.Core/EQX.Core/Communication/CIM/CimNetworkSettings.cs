// CursorAI - Cấu hình mạng CC-Link IE và vùng nhớ Bit/Word cho MCCLinkIE/MPLC.
// EQX.Core là thư viện dùng chung nhiều project; mỗi project bind section riêng
// (ví dụ appsettings.json: "CimNetwork": { ... }) rồi gọi MPLC.Configure(...)/MCCLinkIE.Configure(...)
// một lần khi khởi động, thay cho việc phải sửa hằng số cứng trong EQX.Core.
// Giá trị mặc định dưới đây = đúng giá trị hard-code trước đây, nên project không cấu hình gì vẫn chạy như cũ.

namespace TOPENG_Device
{
    public class CimNetworkSettings
    {
        public bool UseCcLinkIE { get; set; } = true;

        /// <summary>MCCLinkIE.enumChannelType. Mặc định CC_Link_IE_Controller_1 (151).</summary>
        public int ChannelType { get; set; } = 151;
        public int ChannelMode { get; set; } = -1;
        public int NetworkNo { get; set; } = 0;
        public int StationNo { get; set; } = 255;

        public int ReadBaseAddress_B { get; set; } = 0x1000;
        public int ReadBaseAddress_W { get; set; } = 0xD000;
        public int ReadLength_B { get; set; } = 0x1FFF + 1;
        public int ReadLength_W { get; set; } = 0x12FFF + 1;

        public int WriteBaseAddress_B { get; set; } = 0x0000;
        public int WriteBaseAddress_W { get; set; } = 0x0000;
        public int WriteLength_B { get; set; } = 0x0FFF + 1;
        public int WriteLength_W { get; set; } = 0xCFFF + 1;

        /// <summary>Vùng Read phụ cũ (MPLC.PLCReadBaseAddress/Length) — giữ lại để tương thích.</summary>
        public int LegacyReadBaseAddress { get; set; } = 20000;
        public int LegacyReadBaseAddressLength { get; set; } = 2048;
    }
}
