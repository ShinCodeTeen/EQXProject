using EQX.Core.Helpers;
using EQX.InOut.InOut.Analog;
using EQX.Motion.ByVendor.WMX;
using System;
using System.Collections.Generic;

namespace EQX.InOut;

public class WmxAnalogOutputDevice<TEnum> : AnalogOutputDeviceBase<TEnum> where TEnum : Enum
{
    private readonly MotionMasterWmx _master;
    private readonly Dictionary<int, Func<short, double>> _voltReaders = new();
    private readonly Dictionary<int, Func<double, short>> _voltWriters = new();

    public WmxAnalogOutputDevice(MotionMasterWmx master) => _master = master;

    public override bool IsConnected => _master.IsConnected;
    public override bool Connect() => _master.IsConnected;
    public override bool Disconnect() => true;

    public void ConfigureVolt(int channel, double minVolt, double maxVolt, short minRaw, short maxRaw)
    {
        _voltReaders[channel] = raw => AnalogConvertHelper.Convert(raw, minRaw, maxRaw, minVolt, maxVolt);
        _voltWriters[channel] = volt => (short)Math.Round(AnalogConvertHelper.Convert(volt, minVolt, maxVolt, minRaw, maxRaw));
    }

    public void SetVoltConverter(int channel, Func<short, double> reader, Func<double, short> writer)
    {
        _voltReaders[channel] = reader;
        _voltWriters[channel] = writer;
    }

    public override double GetVolt(int channel)
    {
        if (!_master.GetAnalogOutput(channel, out short rawValue)) return 0.0;
        return _voltReaders.TryGetValue(channel, out var reader) ? reader(rawValue) : rawValue;
    }

    public override void SetVolt(int channel, double voltage)
    {
        short raw = _voltWriters.TryGetValue(channel, out var writer)
            ? writer(voltage)
            : (short)Math.Round(voltage);

        _master.SetAnalogOutput(channel, raw);
    }
}
