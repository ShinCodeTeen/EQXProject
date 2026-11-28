using EQX.Core.Communication.Modbus;
using EQX.Device.Indicator;
using NModbus.Extensions.Functions;
using System.ComponentModel;
using System.Text;

namespace EQX.Device.Measurement
{
    public enum EAccura2500CMZData
    {
        EnergyReceived,         // Page 105, Int32
        MaxActivePowerTotal,    // Page 103, Float32
        ABVoltage,              // Page 233, Float32
        BCVoltage,              // Page 234, Float32
        ACurrent,               // Page 102, Float32
        BCurrent,               // Page 102, Float32
        TestData,               // Page 102, Float32
    }

    public class Accura2550CMZ3PModule : ModbusDevice<EAccura2500CMZData>
    {
        public Accura2550CMZ3PModule(int id, string name, IModbusCommunication modbusCommunication)
            : base(id, name, modbusCommunication)
        {
            KeyAddressPairs = new Dictionary<EAccura2500CMZData, ushort>
            {
                { EAccura2500CMZData.EnergyReceived, (ushort)(10501 + (500 * id) + 274 - 1) },
                { EAccura2500CMZData.MaxActivePowerTotal, (ushort)(10501 + (500 * id) + 26 - 1) },
                { EAccura2500CMZData.ABVoltage, 62010 - 1},
                { EAccura2500CMZData.BCVoltage, 62012 - 1},
                { EAccura2500CMZData.ACurrent, (ushort)(10501 + (500 * id) + 0 - 1) },
                { EAccura2500CMZData.BCurrent, (ushort)(10501 + (500 * id) + 2 - 1) },
                { EAccura2500CMZData.TestData, 65527 - 1},
            };
            KeyNumberOfBits = new Dictionary<EAccura2500CMZData, uint>
            {
                { EAccura2500CMZData.EnergyReceived, 32 },
                { EAccura2500CMZData.MaxActivePowerTotal, 32 },
                { EAccura2500CMZData.ABVoltage, 32 },
                { EAccura2500CMZData.BCVoltage, 32 },
                { EAccura2500CMZData.ACurrent, 32 },
                { EAccura2500CMZData.BCurrent, 32 },
                { EAccura2500CMZData.TestData, 32 },
            };
        }

        public int EnergyReceived
        {
            get
            {
                if (this[EAccura2500CMZData.EnergyReceived] is not ushort[] data) return 0;

                return TwoWordsToInt(data);
            }
        }
        public double MaxActivePowerTotal
        {
            get
            {
                if (this[EAccura2500CMZData.MaxActivePowerTotal] is not ushort[] data) return 0;

                return TwoWordsToDouble(data);
            }
        }
        public double ABVoltage
        {
            get
            {
                if (this[EAccura2500CMZData.ABVoltage] is not ushort[] data) return 0;

                return TwoWordsToDouble(data);
            }
        }
        public double BCVoltage
        {
            get
            {
                if (this[EAccura2500CMZData.BCVoltage] is not ushort[] data) return 0;

                return TwoWordsToDouble(data);
            }
        }
        public double ACurrent
        {
            get
            {
                if (this[EAccura2500CMZData.ACurrent] is not ushort[] data) return 0;

                return TwoWordsToDouble(data);
            }
        }
        public double BCurrent
        {
            get
            {
                if (this[EAccura2500CMZData.BCurrent] is not ushort[] data) return 0;

                return TwoWordsToDouble(data);
            }
        }
        public int TestDataInt
        {
            get
            {
                ushort[] data = (ushort[])(this[EAccura2500CMZData.TestData]);

                return TwoWordsToInt(data);
            }
        }
        public double TestDataFloat
        {
            get
            {
                ushort[] data = (ushort[])(this[EAccura2500CMZData.TestData]);
                return TwoWordsToDouble(data);
            }
        }
        private double TwoWordsToDouble(ushort[] data)
        {
            double val = BitConverter.ToSingle(Endian.BigEndian(new byte[] {
                //0x43, 0xBE, 0x19, 0x9A
                    (byte)(data[0] >> 8 & 0xFF),
                    (byte)(data[0] & 0xFF),
                    (byte)(data[1] >> 8 & 0xFF),
                    (byte)(data[1] & 0xFF),
                }), 0);

            return val;
        }
        private int TwoWordsToInt(ushort[] data)
        {
            int val = data[0] << 16 | data[1];

            return val;
        }
    }
}
//A750
//BFE6