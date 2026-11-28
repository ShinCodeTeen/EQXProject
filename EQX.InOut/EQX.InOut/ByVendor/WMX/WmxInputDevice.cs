using EQX.Motion.ByVendor.WMX;

namespace EQX.InOut;

/// <summary>
/// WMX digital input adapter. Đọc IO thông qua MotionMasterWmx mà không truy cập WmxApi trực tiếp.
/// </summary>
public sealed class WmxInputDevice<TEnum> : InputDeviceBase<TEnum>
    where TEnum : Enum
{
    private readonly MotionMasterWmx _master;

    public WmxInputDevice(MotionMasterWmx master)
    {
        _master = master;
    }

    public override bool IsConnected => _master.IsConnected;

    public override bool Connect()
    {
        return _master.IsConnected;
    }

    public override bool Disconnect()
    {
        return true;
    }

    protected override bool ActualGetInput(int index)
    {
        return _master.GetInput(index, out bool value) && value;
    }
}
