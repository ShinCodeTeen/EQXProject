using TOPENG_Device;

namespace EQX.Core.Communication.CIM
{
    public interface ICIMMapHelper
    {
        void GetBitAddress(CIMCommand cmd, out string cimAddress, out string plcAddress);
        void GetWordAddress(CIMCommand cmd, out string cimAddress, out string plcAddress, out int cimLength, out int plcLength);

        void GetBitAddress(EquipEvent cmd, out string cimAddress, out string plcAddress);
        void GetWordAddress(EquipEvent cmd, out string cimAddress, out string plcAddress, out int cimLength, out int plcLength);
    }
}
