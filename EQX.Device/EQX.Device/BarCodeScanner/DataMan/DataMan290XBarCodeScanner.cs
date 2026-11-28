using EQX.Device.CognexDataMan150X;
using log4net;
using System.Globalization;
using System.Runtime.Versioning;
#if DATAMAN_SDK
using Cognex.DataMan.SDK;
using System.Drawing;
using System.Net;
#endif

namespace EQX.Device.BarCodeScanner.DataMan
{
    [SupportedOSPlatform("windows")]
    public class DataMan290XBarCodeScanner : BarCodeScannerBase, ICameraBarCodeScanner, IDisposable
    {
        #region Constants
        public const string DefaultUser = "admin";

        private const string NoSdkBuild = "This build has no DataMan SDK: install Cognex DataMan Software on the build PC and rebuild";
        private const string NoSdkRuntime = "Cognex.DataMan.SDK.PC.dll is missing next to the application";
        private const string NotConnected = "Not connected to the DataMan reader";
        private const int ConnectTimeoutMs = 3000;
        private const int CommandTimeoutMs = 3000;
        private const int LiveIntervalMs = 100;
        private const int TuneStatusIntervalMs = 500;
        private const int KeepAliveTimeoutMs = 3000;
        private const int KeepAliveIntervalMs = 2000;
        private const int LateResultWindowMs = 1000;
        private const string SingleTriggerType = "0";
        #endregion

        #region Fields
        private readonly ILog _log;
        private readonly object _commandLock = new object();
        private object? _reader;
        private Timer? _reconnectTimer;
        private Timer? _noReadTimer;
        private CancellationTokenSource? _liveCancel;
        private int _reconnecting;
        private volatile bool _isConnected;
        private volatile bool _isOnline;
        private volatile bool _isLive;
        private volatile bool _wantConnected;
        private volatile bool _triggerPending;
        private string? _lastLoggedError;
        private string _lastBarcode = string.Empty;
        private long _noReadReportedAt;
        #endregion

        #region Constructor
        public DataMan290XBarCodeScanner(int id, string name, string host, string user = DefaultUser, string password = "")
            : base(id, name)
        {
            Host = host;
            User = user;
            Password = password;
            _log = LogManager.GetLogger(name);
        }
        #endregion

        #region Properties
        public string Host { get; }
        public string User { get; }
        public string Password { get; }
        public string LastError { get; protected set; } = string.Empty;
        public string LastResponse { get; protected set; } = string.Empty;
        public string NoReadText { get; set; } = string.Empty;
        public int ResultTimeoutMs { get; set; } = 3000;
        public bool ReceiveImages { get; set; }
        public bool AutoReconnect { get; set; } = true;
        public int ReconnectIntervalMs { get; set; } = 5000;
        public bool SetSingleTriggerOnConnect { get; set; } = true;

        public override bool IsConnected => _isConnected;
        public virtual bool IsOnline => _isOnline;
        public virtual bool IsLive => _isLive;
        #endregion

        #region Events
        public event EventHandler<BarcodeImage>? ImageReceived;
        public event EventHandler<BarcodeReadResult>? ReadCompleted;
        public event EventHandler? ConnectionChanged;
        #endregion

        #region Barcode scanner
        public override bool Connect() => Run($"Connect {Host}", true, () => ConnectCore());
        public override bool Disconnect() => Run("Disconnect", true, () => DisconnectCore());
        public override bool Trigger() => Run("Trigger", false, () => TriggerCore());

        public override bool SendCommand(string command)
        {
            string? payload = null;
            if (Run($"DMCC {command}", true, () => SendCore(command, out payload)) == false) return false;

            LastResponse = payload ?? string.Empty;
            OnRawDataReceived(LastResponse);
            return true;
        }

        public override bool GetResult()
        {
            if (_lastBarcode.Length == 0) return Fail("No code read yet");

            OnBarcodeReceived(_lastBarcode);
            return true;
        }

        public override bool GetFirmware()
        {
            string? version = GetSetting("DEVICE.FIRMWARE-VER");
            if (version == null) return false;

            OnRawDataReceived(version);
            return true;
        }

        public bool Read(int timeoutMs, out string barcode)
        {
            barcode = string.Empty;
            BarcodeReadResult? result = null;
            using var done = new ManualResetEventSlim();
            void Handler(object? sender, BarcodeReadResult read)
            {
                result ??= read;
                done.Set();
            }

            ReadCompleted += Handler;
            try
            {
                if (Trigger() == false) return false;
                if (done.Wait(timeoutMs) == false)
                {
                    StopTrigger();
                    return Fail($"Read: no result within {timeoutMs} ms");
                }
                if (result!.IsOk == false) return Fail("Read: no code read (NG)");

                barcode = result.Barcode;
                return true;
            }
            finally
            {
                ReadCompleted -= Handler;
            }
        }
        #endregion

        #region Reader settings
        public virtual bool SetOnline(bool online) => Fail("DataMan readers have no software online/offline switch");
        public virtual bool SetLive(bool live) => Run($"Live {live}", true, () => SetLiveCore(live));

        public virtual string? GetSetting(string name)
        {
            string? payload = null;
            return Run($"GET {name}", false, () => SendCore($"GET {name}", out payload)) ? payload?.Trim() : null;
        }

        public virtual bool SetSetting(string name, string value) => Run($"SET {name} {value}", true, () => SendCore($"SET {name} {value}", out _));
        public bool SetExposure(int microseconds) => SetSetting("CAMERA.EXPOSURE", microseconds.ToString(CultureInfo.InvariantCulture));
        public bool SetGain(float gain) => SetSetting("CAMERA.GAIN", gain.ToString("0.00", CultureInfo.InvariantCulture));
        public bool SetAutoExposure(bool enabled) => SetSetting("CAMERA.AUTO-REGULATION", enabled ? "ON" : "OFF");
        public virtual bool SaveSettings() => Run("CONFIG.SAVE", true, () => SendCore("CONFIG.SAVE", out _));

        public virtual bool Tune(int timeoutMs, CancellationToken token = default)
        {
            if (Run("TUNE.START", true, () => SendCore("TUNE.START", out _)) == false) return false;

            long deadline = Environment.TickCount64 + timeoutMs;
            while (true)
            {
                if (token.IsCancellationRequested)
                {
                    Run("TUNE.CANCEL", true, () => SendCore("TUNE.CANCEL", out _));
                    return Fail("Tune cancelled");
                }
                if (Environment.TickCount64 > deadline)
                {
                    Run("TUNE.CANCEL", true, () => SendCore("TUNE.CANCEL", out _));
                    return Fail($"Tune: not finished within {timeoutMs} ms");
                }

                token.WaitHandle.WaitOne(TuneStatusIntervalMs);
                string? status = GetSetting("TUNE.STATUS");
                if (status == null) return false;
                if (status.Equals("OFF", StringComparison.OrdinalIgnoreCase))
                {
                    _log.Info("Tune finished");
                    return true;
                }
            }
        }

        public void Dispose()
        {
            Disconnect();
            GC.SuppressFinalize(this);
        }
        #endregion

        #region Protected
        protected bool Fail(string error)
        {
            LastError = error;
            if (error != _lastLoggedError)
            {
                _lastLoggedError = error;
                _log.Error(error);
            }
            return false;
        }

        protected void OnReadCompleted(BarcodeReadResult result)
        {
            ReadCompleted?.Invoke(this, result);
        }

        protected void OnConnectionChanged()
        {
            ConnectionChanged?.Invoke(this, EventArgs.Empty);
        }
        #endregion

        #region Private
        private bool Run(string action, bool logSuccess, Func<bool> work)
        {
            try
            {
                if (work() == false) return false;

                LastError = string.Empty;
                _lastLoggedError = null;
                if (logSuccess) _log.Info(action);
                return true;
            }
            catch (Exception ex) when (IsMissingSdk(ex))
            {
                return Fail($"{action}: {NoSdkRuntime}");
            }
            catch (Exception ex)
            {
                return Fail($"{action}: {Describe(ex)}");
            }
        }

        private static string Describe(Exception ex)
        {
            Exception inner = ex.GetBaseException();
            return inner.Message.StartsWith("Exception of type", StringComparison.Ordinal) ? inner.GetType().Name : inner.Message;
        }

        private static bool IsMissingSdk(Exception ex)
        {
            return ex is FileNotFoundException or FileLoadException or TypeLoadException
                && ex.Message.Contains("Cognex", StringComparison.OrdinalIgnoreCase);
        }

        private void SetState(bool connected, bool online, bool live)
        {
            bool changed = connected != _isConnected || online != _isOnline || live != _isLive;
            _isConnected = connected;
            _isOnline = online;
            _isLive = live;
            if (changed) OnConnectionChanged();
        }

        private void StartReconnect()
        {
            if (AutoReconnect == false || _reconnectTimer != null) return;

            _reconnectTimer = new Timer(_ => ReconnectTick(), null, ReconnectIntervalMs, ReconnectIntervalMs);
        }

        private void StopReconnect()
        {
            _reconnectTimer?.Dispose();
            _reconnectTimer = null;
        }

        private void ReconnectTick()
        {
            if (_wantConnected == false || _isConnected) return;
            if (Interlocked.Exchange(ref _reconnecting, 1) == 1) return;

            try
            {
                Run($"Reconnect {Host}", true, () => ConnectCore());
            }
            finally
            {
                Interlocked.Exchange(ref _reconnecting, 0);
            }
        }
        #endregion

#if DATAMAN_SDK
        #region DataMan SDK
        private DataManSystem Reader => (DataManSystem)_reader!;

        private bool ConnectCore()
        {
            ReleaseSession();
            _wantConnected = true;
            StartReconnect();

            var connector = new EthSystemConnector(IPAddress.Parse(Host)) { UserName = User, Password = Password };
            var reader = new DataManSystem(connector) { DefaultTimeout = CommandTimeoutMs };
            Attach(reader);
            try
            {
                reader.Connect(ConnectTimeoutMs);
                reader.SetResultTypes(ReceiveImages ? ResultTypes.ReadString | ResultTypes.Image : ResultTypes.ReadString);
                reader.SetKeepAliveOptions(true, KeepAliveTimeoutMs, KeepAliveIntervalMs);
            }
            catch (LoginFailedException)
            {
                Detach(reader);
                reader.Dispose();
                return Fail($"Connect {Host}: login refused for user {User}");
            }
            catch
            {
                Detach(reader);
                reader.Dispose();
                throw;
            }

            _reader = reader;
            SetState(true, true, false);
            if (SetSingleTriggerOnConnect) EnsureSingleTrigger();
            return true;
        }

        private void EnsureSingleTrigger()
        {
            try
            {
                string current;
                lock (_commandLock)
                {
                    current = (Reader.SendCommand("GET TRIGGER.TYPE").PayLoad ?? string.Empty).Trim();
                    if (current == SingleTriggerType) return;

                    Reader.SendCommand($"SET TRIGGER.TYPE {SingleTriggerType}");
                }
                _log.Info($"TRIGGER.TYPE {current} -> {SingleTriggerType} (Single), not saved to the reader");
            }
            catch (Exception ex)
            {
                Fail($"TRIGGER.TYPE: {Describe(ex)}");
            }
        }

        private bool DisconnectCore()
        {
            _wantConnected = false;
            StopReconnect();
            ReleaseSession();
            return true;
        }

        private void ReleaseSession()
        {
            StopLive();
            _triggerPending = false;
            _noReadTimer?.Dispose();
            _noReadTimer = null;

            if (_reader != null)
            {
                DataManSystem reader = Reader;
                _reader = null;
                Detach(reader);
                try
                {
                    reader.Disconnect();
                }
                finally
                {
                    reader.Dispose();
                }
            }

            SetState(false, false, false);
        }

        private void Attach(DataManSystem reader)
        {
            reader.ReadStringArrived += OnReadStringArrived;
            reader.ImageArrived += OnImageArrived;
            reader.SystemDisconnected += OnSystemDisconnected;
            reader.SystemWentOnline += OnSystemWentOnline;
            reader.SystemWentOffline += OnSystemWentOffline;
            reader.KeepAliveResponseMissed += OnKeepAliveResponseMissed;
        }

        private void Detach(DataManSystem reader)
        {
            reader.ReadStringArrived -= OnReadStringArrived;
            reader.ImageArrived -= OnImageArrived;
            reader.SystemDisconnected -= OnSystemDisconnected;
            reader.SystemWentOnline -= OnSystemWentOnline;
            reader.SystemWentOffline -= OnSystemWentOffline;
            reader.KeepAliveResponseMissed -= OnKeepAliveResponseMissed;
        }

        private bool SendCore(string command, out string? payload)
        {
            payload = null;
            if (_reader == null || _isConnected == false) return Fail(NotConnected);

            lock (_commandLock)
            {
                payload = Reader.SendCommand(command).PayLoad;
            }
            return true;
        }

        private bool TriggerCore()
        {
            if (_reader == null || _isConnected == false) return Fail(NotConnected);

            _triggerPending = true;
            _noReadTimer?.Dispose();
            _noReadTimer = new Timer(_ => OnNoReadTimeout(), null, ResultTimeoutMs, Timeout.Infinite);
            lock (_commandLock)
            {
                Reader.SendCommand("TRIGGER ON");
            }
            return true;
        }

        private void StopTrigger()
        {
            _triggerPending = false;
            try
            {
                if (_reader != null && _isConnected)
                {
                    lock (_commandLock)
                    {
                        Reader.SendCommand("TRIGGER OFF");
                    }
                }
            }
            catch (Exception ex)
            {
                Fail($"TRIGGER OFF: {Describe(ex)}");
            }
        }

        private void OnNoReadTimeout()
        {
            if (_triggerPending == false) return;

            StopTrigger();
            _noReadReportedAt = Environment.TickCount64;
            OnReadCompleted(new BarcodeReadResult(-1, false, string.Empty, DateTime.Now));
        }

        private bool SetLiveCore(bool live)
        {
            if (_reader == null || _isConnected == false) return Fail(NotConnected);

            if (live)
            {
                lock (_commandLock)
                {
                    Reader.SendCommand("SET LIVEIMG.MODE 2");
                }
                StartLive();
            }
            else
            {
                StopLive();
                lock (_commandLock)
                {
                    Reader.SendCommand("SET LIVEIMG.MODE 0");
                }
            }

            SetState(_isConnected, _isOnline, live);
            return true;
        }

        private void StartLive()
        {
            StopLive();
            var cancel = new CancellationTokenSource();
            _liveCancel = cancel;
            Task.Run(() => LiveLoop(cancel.Token));
        }

        private void StopLive()
        {
            _liveCancel?.Cancel();
            _liveCancel = null;
        }

        private void LiveLoop(CancellationToken token)
        {
            while (token.IsCancellationRequested == false)
            {
                try
                {
                    Image? image;
                    lock (_commandLock)
                    {
                        image = _reader == null ? null : Reader.GetLiveImage(ImageFormat.jpeg, ImageSize.Quarter, ImageQuality.Medium);
                    }

                    using (image)
                    {
                        if (image != null && ImageReceived != null)
                        {
                            using var bitmap = new Bitmap(image);
                            ImageReceived.Invoke(this, BarcodeImageConverter.FromBitmap(bitmap));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Fail($"Live: {Describe(ex)}");
                }

                token.WaitHandle.WaitOne(LiveIntervalMs);
            }
        }

        private void OnReadStringArrived(object sender, ReadStringArrivedEventArgs e)
        {
            if (_triggerPending == false && Environment.TickCount64 - _noReadReportedAt < LateResultWindowMs)
            {
                _log.Warn($"Result {e.ResultId} arrived after NG was reported, ignored: {e.ReadString}");
                return;
            }

            _triggerPending = false;
            _noReadTimer?.Dispose();
            _noReadTimer = null;

            string barcode = (e.ReadString ?? string.Empty).Trim();
            bool ok = barcode.Length > 0 && barcode != NoReadText;
            OnReadCompleted(new BarcodeReadResult(e.ResultId, ok, ok ? barcode : string.Empty, DateTime.Now));
            if (ok == false) return;

            _lastBarcode = barcode;
            OnRawDataReceived(barcode);
            OnBarcodeReceived(barcode);
        }

        private void OnImageArrived(object sender, ImageArrivedEventArgs e)
        {
            try
            {
                if (ImageReceived == null || e.Image == null) return;

                using var bitmap = new Bitmap(e.Image);
                ImageReceived.Invoke(this, BarcodeImageConverter.FromBitmap(bitmap));
            }
            catch (Exception ex)
            {
                Fail($"Image: {Describe(ex)}");
            }
        }

        private void OnSystemDisconnected(object sender, EventArgs e)
        {
            SetState(false, false, false);
            Fail($"{Host}: connection lost");
        }

        private void OnKeepAliveResponseMissed(object sender, EventArgs e)
        {
            SetState(false, false, false);
            Fail($"{Host}: no keep-alive answer within {KeepAliveTimeoutMs} ms, connection lost");
        }

        private void OnSystemWentOnline(object sender, EventArgs e)
        {
            SetState(_isConnected, true, _isLive);
        }

        private void OnSystemWentOffline(object sender, EventArgs e)
        {
            SetState(_isConnected, false, _isLive);
        }
        #endregion
#else
        #region No DataMan SDK
        private bool ConnectCore() => Fail(NoSdkBuild);
        private bool DisconnectCore() => true;
        private bool SendCore(string command, out string? payload)
        {
            payload = null;
            return Fail(NoSdkBuild);
        }
        private bool TriggerCore() => Fail(NoSdkBuild);
        private void StopTrigger() => _triggerPending = false;
        private bool SetLiveCore(bool live) => Fail(NoSdkBuild);
        #endregion
#endif
    }
}
