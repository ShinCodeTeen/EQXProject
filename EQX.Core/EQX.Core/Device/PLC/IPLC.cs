using EQX.Core.Common;

namespace EQX.Core.Device.PLC
{
    public interface IPLC : IIdentifier, IHandleConnection
    {
        string LastError { get; }

        bool ReadBit(string device, out bool value);
        bool WriteBit(string device, bool value);

        bool ReadWords(string device, short[] values);
        bool WriteWords(string device, short[] values);
    }
}
