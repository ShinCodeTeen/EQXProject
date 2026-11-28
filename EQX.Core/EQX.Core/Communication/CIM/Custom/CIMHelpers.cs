namespace EQX.Core.Communication.CIM
{
    public class CIMHelpers
    {
        /// <summary>
        /// Lấy địa chỉ Word Address của Parameter dưới dạng số nguyên (Int / Decimal)
        /// </summary>
        /// <param name="index">Vị trí của Parameter (Bắt đầu từ 1)</param>
        /// <param name="isCimToPlc">False: Chiều PLC->CIM (W 9224), True: Chiều CIM->PLC (W DF80)</param>
        /// <returns>Địa chỉ Word dạng Decimal</returns>
        public static int GetParameterWordAddressInt(int index, bool isCimToPlc = false)
        {
            if (index < 1)
                throw new ArgumentException("Index của Parameter phải bắt đầu từ 1.");

            // Tổng số lượng Parameter tối đa cho phép: (4000 tổng - 22 header) / 2 = 1989
            if (index > 1989)
                throw new ArgumentOutOfRangeException("Index vượt quá giới hạn tối đa cho phép (1989).");

            // Lấy địa chỉ gốc (Base Address) hệ Hex chuyển sang Dec
            // W 9224 (Hex) = 37412 (Dec)
            // W DF80 (Hex) = 57216 (Dec)
            int baseAddressDec = isCimToPlc ? 0xDF80 : 0x9224;

            // Kích thước Header là 22 Words (Mode: 2 + PPID: 20)
            int headerOffset = 22;

            // Mỗi Parameter dài 2 Words
            int parameterLength = 2;

            // Công thức tính địa chỉ = Địa chỉ gốc + Header + ((Index - 1) * 2)
            int targetAddressDec = baseAddressDec + headerOffset + ((index - 1) * parameterLength);

            return targetAddressDec;
        }

        /// <summary>
        /// Lấy địa chỉ Word Address của một PPID trong PPID List dưới dạng số nguyên (Decimal)
        /// </summary>
        /// <param name="index">Vị trí của PPID trong danh sách (Từ 1 đến 100)</param>
        /// <returns>Địa chỉ Word dạng Decimal</returns>
        public static int GetPpidListWordAddressInt(int index)
        {
            // Kiểm tra giới hạn Index (Từ 1 đến tối đa 100 theo MAP)
            if (index < 1 || index > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index của PPID trong PPID List phải nằm trong khoảng từ 1 đến 100.");
            }

            // Địa chỉ gốc (Base Address) của PPID#1 là W 8A54 (Hex)
            int baseAddressDec = 0x8A54;

            // Mỗi chuỗi PPID dài 20 Words
            int ppidLength = 20;

            // Công thức: Địa chỉ = Base Address + ((Index - 1) * 20)
            int targetAddressDec = baseAddressDec + ((index - 1) * ppidLength);

            return targetAddressDec;
        }

        /// <summary>
        /// Lấy địa chỉ Word Address của một ECM dưới dạng số nguyên (Decimal)
        /// </summary>
        /// <param name="index">Vị trí của ECM (Bắt đầu từ 1)</param>
        /// <param name="ecmLength">Độ dài Word của 1 item ECM (Thay đổi theo Map thực tế, mặc định giả định là 2)</param>
        /// <returns>Địa chỉ Word dạng Decimal</returns>
        public static int GetEcmWordAddressInt(int index, int ecmLength = 2)
        {
            if (index < 1)
                throw new ArgumentOutOfRangeException(nameof(index), "Index của ECM phải bắt đầu từ 1.");

            // Địa chỉ gốc (Base Address) của dải ECMPARAMETER là W A1C4 (Hex)
            int baseAddressDec = 0xA1C4;

            // Tổng chiều dài dải nhớ ECM là 3600 Words
            int maxTotalWords = 3600;

            // Công thức tính: Địa chỉ = Địa chỉ gốc + ((Index - 1) * Độ dài 1 ECM)
            int targetAddressDec = baseAddressDec + ((index - 1) * ecmLength);

            // Kiểm tra an toàn: Đảm bảo địa chỉ tính ra không vượt quá vùng nhớ cho phép (A1C4 + 3600)
            if (targetAddressDec >= baseAddressDec + maxTotalWords)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index vượt quá giới hạn tổng dung lượng 3600 Words của dải nhớ ECM.");
            }

            return targetAddressDec;
        }

    }
}
