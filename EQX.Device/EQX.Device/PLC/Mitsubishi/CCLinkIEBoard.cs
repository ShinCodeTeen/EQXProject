using EQX.Core.Device.PLC;
using log4net;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using TOPENG_Device;

namespace EQX.Device.PLC.Mitsubishi
{
    public class CCLinkIEBoard : IPLC
    {
        #region Constants
        public const short ControllerChannel1 = 151;
        #endregion

        #region Fields
        private readonly object _lock = new object();
        private readonly BlockingCollection<Action> _calls = new BlockingCollection<Action>();
        private readonly Thread _worker;
        private readonly ILog _log;
        private int? _path;
        #endregion

        #region Properties
        public int Id { get; init; }
        public string Name { get; init; }

        public short Channel { get; }
        public int NetworkNo { get; }
        public int StationNo { get; }

        public bool IsConnected => _path != null;

        public string LastError { get; protected set; } = string.Empty;
        #endregion

        #region Constructor
        public CCLinkIEBoard(int id, string name, int stationNo, int networkNo = MelsecAddress.OwnNetworkNo, short channel = ControllerChannel1)
        {
            Id = id;
            Name = name;
            StationNo = stationNo;
            NetworkNo = networkNo;
            Channel = channel;
            _log = LogManager.GetLogger(Name);

            _worker = new Thread(() =>
            {
                foreach (Action call in _calls.GetConsumingEnumerable()) call();
            })
            { IsBackground = true, Name = $"{Name} data link" };
            _worker.Start();
        }
        #endregion

        #region Connection
        public bool Connect()
        {
            lock (_lock)
            {
                if (_path != null) return true;

                try
                {
                    int path = 0;
                    int result = OnWorker(() => Open(Channel, out path));
                    if (result != 0) return Fail($"mdOpen channel {Channel}: error {result} ({ErrorText(result)})");

                    _path = path;
                    LastError = string.Empty;
                    _log.Info($"Opened channel {Channel}");
                    return true;
                }
                catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
                {
                    return Fail($"MDFUNC32.dll unavailable, install the CC-Link IE board driver: {ex.Message}", ex);
                }
            }
        }

        public bool Disconnect()
        {
            lock (_lock)
            {
                if (_path is int path)
                {
                    _path = null;
                    OnWorker(() => Close(path));
                    _log.Info($"Closed channel {Channel}");
                }
                return true;
            }
        }

        public bool IsLinkOk()
        {
            short[] sb = new short[5];
            if (ReadWords("SB0", sb) == false) return false;

            if (IsSet(sb, 0x20)) return Fail("SB20: own station module error");
            if (IsSet(sb, 0x47)) return Fail("SB47: own station baton pass error");
            if (IsSet(sb, 0x49)) return Fail("SB49: own station data link error");

            return true;
        }
        #endregion

        #region Read / Write
        public bool ReadBit(string device, out bool value)
        {
            value = false;
            if (ResolveBit(device, out MelsecAddress address) == false) return false;

            short[] word = new short[1];
            MelsecAddress wordAddress = address with { Number = address.Number & ~0xF };
            if (Execute($"Read {device}", path => Receive(path, wordAddress, word)) == false) return false;

            value = IsSet(word, address.Number & 0xF);
            return true;
        }

        public bool WriteBit(string device, bool value)
        {
            if (ResolveBit(device, out MelsecAddress address) == false) return false;

            return Execute($"Write {device}", path => SetBit(path, address, value));
        }

        public bool ReadWords(string device, short[] values)
        {
            if (ResolveBlock(device, values, out MelsecAddress address) == false) return false;

            return Execute($"Read {device} x{values.Length}", path => Receive(path, address, values));
        }

        public bool WriteWords(string device, short[] values)
        {
            if (ResolveBlock(device, values, out MelsecAddress address) == false) return false;

            return Execute($"Write {device} x{values.Length}", path => Send(path, address, values));
        }
        #endregion

        #region Data link library
        protected virtual int Open(short channel, out int path)
        {
            path = 0;
            return MCCLinkIE.mdopen(channel, -1, ref path);
        }

        protected virtual int Close(int path)
        {
            return MCCLinkIE.mdclose(path);
        }

        protected virtual int Receive(int path, MelsecAddress address, short[] buffer)
        {
            int size = buffer.Length * 2;
            return MCCLinkIE.mdreceiveex(path, address.NetworkNo, address.StationNo, address.DeviceType, address.Number, ref size, ref Unsafe.As<short, int>(ref buffer[0]));
        }

        protected virtual int Send(int path, MelsecAddress address, short[] values)
        {
            int size = values.Length * 2;
            return MCCLinkIE.mdsendex(path, address.NetworkNo, address.StationNo, address.DeviceType, address.Number, ref size, ref Unsafe.As<short, int>(ref values[0]));
        }

        protected virtual int SetBit(int path, MelsecAddress address, bool value)
        {
            return value
                ? MCCLinkIE.mddevset(path, address.StationNo, address.DeviceType, address.Number)
                : MCCLinkIE.mddevrst(path, address.StationNo, address.DeviceType, address.Number);
        }
        #endregion

        #region Private
        private T OnWorker<T>(Func<T> call)
        {
            if (Thread.CurrentThread == _worker) return call();

            T result = default!;
            ExceptionDispatchInfo? error = null;
            using var done = new ManualResetEventSlim();
            _calls.Add(() =>
            {
                try
                {
                    result = call();
                }
                catch (Exception ex)
                {
                    error = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    done.Set();
                }
            });

            done.Wait();
            error?.Throw();
            return result;
        }

        private bool Execute(string action, Func<int, int> call)
        {
            lock (_lock)
            {
                if (_path is not int path) return Fail($"{action}: not connected");

                int result = OnWorker(() => call(path));
                if (result is 102 or 103) result = OnWorker(() => call(path));
                if (result != 0) return Fail($"{action}: error {result} ({ErrorText(result)})");

                LastError = string.Empty;
                return true;
            }
        }

        private bool Resolve(string device, out MelsecAddress address)
        {
            if (MelsecAddress.TryParse(device, NetworkNo, StationNo, out address)) return true;

            return Fail($"{device}: unknown device");
        }

        private bool ResolveBit(string device, out MelsecAddress address)
        {
            if (Resolve(device, out address) == false) return false;
            if (address.IsBit == false) return Fail($"{device}: not a bit device");

            return true;
        }

        private bool ResolveBlock(string device, short[] values, out MelsecAddress address)
        {
            if (Resolve(device, out address) == false) return false;
            if (values.Length == 0) return Fail($"{device}: no words requested");
            if (address.IsBit && address.Number % 16 != 0) return Fail($"{device}: bit device block must start at a multiple of 16");

            return true;
        }

        private static bool IsSet(short[] words, int bit)
        {
            return ((words[bit / 16] >> (bit % 16)) & 1) != 0;
        }

        private static string ErrorText(int code) => code switch
        {
            1 => "driver not started",
            2 => "time-out",
            66 => "channel already opened",
            68 or -1 => "path error",
            69 => "unsupported function",
            70 => "station number error",
            100 => "board busy",
            102 or 103 => "board driver I/F error",
            130 or -2 => "start device number error",
            131 or -5 => "size error",
            133 => "parameter error",
            -3 => "device type error",
            -8 => "channel number error",
            -16 => "network or station number error",
            _ => "see MELSEC Data Link Library manual",
        };

        private bool Fail(string message, Exception? ex = null)
        {
            LastError = message;
            _log.Error(message, ex);
            return false;
        }
        #endregion
    }
}
