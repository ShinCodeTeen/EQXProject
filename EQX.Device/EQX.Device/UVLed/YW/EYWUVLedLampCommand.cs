using System;

namespace EQX.Device.UVLed.YW
{
    /// <summary>
    /// Bitmask written to holding register 44 to turn channels ON/OFF while MODBUS control is selected
    /// (holding register 43 = 1). Registers 43 and 44 are NOT retained after power-up (both reset to 0),
    /// so register 43 must be re-armed before every command sequence.
    /// </summary>
    [Flags]
    public enum EYWUVLedLampCommand : ushort
    {
        AllOff = 0x0000,
        Channel1On = 0x0001,
        Channel2On = 0x0002,
        AllOn = Channel1On | Channel2On,
    }
}
