using EQX.Motion.ByVendor.WMX;

namespace EQX.InOut;

/// <summary>
/// WMX digital output adapter. Đọc/ghi IO thông qua MotionMasterWmx mà không truy cập WmxApi trực tiếp.
/// </summary>
public sealed class WmxOutputDevice<TEnum> : OutputDeviceBase<TEnum>
    where TEnum : Enum
{
    private readonly MotionMasterWmx _master;

    public WmxOutputDevice(MotionMasterWmx master)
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

    protected override bool GetOutput(int index)
    {
        return _master.GetOutput(index, out bool value) && value;
    }

    protected override bool SetOutput(int index, bool value)
    {
        return _master.SetOutput(index, value);
    }
}
