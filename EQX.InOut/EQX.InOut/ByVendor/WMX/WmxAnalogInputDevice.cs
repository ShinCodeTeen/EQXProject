using EQX.Core.Helpers;
using EQX.InOut.InOut.Analog;
using EQX.Motion.ByVendor.WMX;
using System;
using System.Collections.Generic;

namespace EQX.InOut;

public class WmxAnalogInputDevice<TEnum> : AnalogInputDeviceBase<TEnum> where TEnum : Enum
{
    private readonly MotionMasterWmx _master;
    private readonly Dictionary<int, Func<short, double>> _voltConverters = new();
    private readonly Dictionary<int, Func<short, double>> _currentConverters = new();

    public WmxAnalogInputDevice(MotionMasterWmx master) => _master = master;

    public override bool IsConnected => _master.IsConnected;
    public override bool Connect() => _master.IsConnected;
    public override bool Disconnect() => true;

    public void ConfigureVolt(int channel, double minVolt, double maxVolt, short minRaw, short maxRaw)
    {
        _voltConverters[channel] = raw => AnalogConvertHelper.Convert(raw, minRaw, maxRaw, minVolt, maxVolt);
    }

    public void ConfigureCurrent(int channel, double minCurrent, double maxCurrent, short minRaw, short maxRaw)
    {
        _currentConverters[channel] = raw => AnalogConvertHelper.Convert(raw, minRaw, maxRaw, minCurrent, maxCurrent);
    }

    public void SetVoltConverter(int channel, Func<short, double> converter) => _voltConverters[channel] = converter;

    public void SetCurrentConverter(int channel, Func<short, double> converter) => _currentConverters[channel] = converter;

    public override double GetVolt(int channel)
    {
        if (!_master.GetAnalogInput(channel, out short rawValue)) return 0.0;
        return _voltConverters.TryGetValue(channel, out var converter) ? converter(rawValue) : rawValue;
    }

    public override double GetCurrent(int channel)
    {
        if (!_master.GetAnalogInput(channel, out short rawValue)) return 0.0;
        return _currentConverters.TryGetValue(channel, out var converter) ? converter(rawValue) : rawValue;
    }
}
