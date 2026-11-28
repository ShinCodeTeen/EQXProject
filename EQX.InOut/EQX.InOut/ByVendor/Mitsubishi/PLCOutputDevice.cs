using EQX.Core.Device.PLC;

namespace EQX.InOut
{
    public class PLCOutputDevice<TEnum> : OutputDeviceBase<TEnum> where TEnum : Enum
    {
        public PLCOutputDevice(IPLC plc, string deviceCode = "LB", int startAddress = 0)
        {
            _plc = plc;
            DeviceCode = deviceCode;
            StartAddress = startAddress;
            MaxPin = PLCBitAddress.PinCount<TEnum>();
        }

        public string DeviceCode { get; }
        public int StartAddress { get; }

        public override bool IsConnected => _plc.IsConnected;

        public string GetAddress(int index) => PLCBitAddress.Format(DeviceCode, StartAddress + index);

        protected override bool GetOutput(int index)
        {
            return _plc.ReadBit(GetAddress(index), out bool value) && value;
        }

        protected override bool SetOutput(int index, bool value)
        {
            return _plc.WriteBit(GetAddress(index), value);
        }

        private readonly IPLC _plc;
    }
}
