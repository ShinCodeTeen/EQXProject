using EQX.Device.CognexDataMan150X;
using log4net;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
#if INSIGHT_SDK
using Cognex.InSight;
using Cognex.InSight.Graphic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net.Sockets;
#endif

namespace EQX.Device.BarCodeScanner.InSight
{
    [SupportedOSPlatform("windows")]
    public class InSightBarCodeScanner : BarCodeScannerBase, ICameraBarCodeScanner, IDisposable
    {
        #region Constants
        public const string DefaultUser = "admin";

        private const string NoSdkBuild = "This build has no In-Sight SDK: install Cognex In-Sight SDK on the build PC and rebuild";
        private const string NoSdkRuntime = "In-Sight SDK is not installed on this PC: install Cognex In-Sight Core Components";
        private const string NotConnected = "Not connected to the In-Sight sensor";
        private const int InSightPort = 1069;
        private const int ProbeTimeoutMs = 2000;
        private const int CallTimeoutMs = 10000;
        private const int ConnectCallTimeoutMs = 30000;
        private const int JobCallTimeoutMs = 60000;
        private const int TagReloadIntervalMs = 5000;
        private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        private static readonly string[] AssemblyFolders =
        {
            Path.Combine(WindowsFolder, @"Microsoft.NET\assembly\GAC_MSIL"),
            Path.Combine(WindowsFolder, @"assembly\GAC_MSIL"),
        };
        private static readonly Regex CellAddress = new Regex("^[A-Za-z]{1,3}[0-9]+$");
        #endregion

        #region Fields
        private readonly ILog _log;
        private readonly Lazy<StaMessageLoop> _loop;
        private readonly Dictionary<string, object> _tagLocations = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private object? _insight;
        private Timer? _reconnectTimer;
        private int _reconnecting;
        private volatile bool _isConnected;
        private volatile bool _isOnline;
        private volatile bool _isLive;
        private volatile bool _wantConnected;
        private string? _lastLoggedError;
        private long _tagsLoadedAt;
        #endregion

        #region Constructor
        static InSightBarCodeScanner()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            AssemblyLoadContext.Default.Resolving += ResolveCognexAssembly;
        }

        public InSightBarCodeScanner(int id, string name, string host, string resultTag, string user = DefaultUser, string password = "")
            : base(id, name)
        {
            Host = host;
            ResultTag = resultTag;
            User = user;
            Password = password;
            _log = LogManager.GetLogger(name);
            _loop = new Lazy<StaMessageLoop>(() => new StaMessageLoop($"{name} In-Sight"));
        }
        #endregion

        #region Properties
        public static bool IsSdkAvailable =>
#if INSIGHT_SDK
            FindAssemblyFile(new AssemblyName("Cognex.InSight")) != null;
#else
            false;
#endif

        public string Host { get; }
        public string User { get; }
        public string Password { get; }
        public string ResultTag { get; set; }
        public string LastError { get; protected set; } = string.Empty;
        public bool AutoReconnect { get; set; } = true;
        public int ReconnectIntervalMs { get; set; } = 5000;
        public bool ForceConnect { get; set; }
        public bool DrawGraphics { get; set; } = true;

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
        public override bool Connect() => Execute($"Connect {Host}", true, () => ConnectCore(), ConnectCallTimeoutMs);
        public override bool Disconnect() => Execute("Disconnect", true, () => DisconnectCore());
        public override bool Trigger() => Execute("Trigger", false, () => TriggerCore());
        public override bool GetFirmware() => Execute("GetFirmware", false, () => GetFirmwareCore());

        public override bool SendCommand(string command)
        {
            return Fail($"{command}: native mode commands are not used with the In-Sight SDK, use the Set and GetCellText methods");
        }

        public override bool GetResult()
        {
            string? barcode = null;
            if (Execute($"GetResult {ResultTag}", false, () => GetCellTextCore(ResultTag, out barcode)) == false) return false;
            if (string.IsNullOrWhiteSpace(barcode)) return Fail($"{ResultTag}: no code read");

            OnRawDataReceived(barcode);
            OnBarcodeReceived(barcode.Trim());
            return true;
        }

        public bool Read(int timeoutMs, out string barcode)
        {
            barcode = string.Empty;
            if (_loop.IsValueCreated && _loop.Value.IsLoopThread) return Fail("Read cannot be called from a scanner event handler");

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
                if (done.Wait(timeoutMs) == false) return Fail($"Read: no result within {timeoutMs} ms");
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

        #region Sensor settings
        public virtual bool SetOnline(bool online) => Execute($"Online {online}", true, () => SetOnlineCore(online));
        public virtual bool SetLive(bool live) => Execute($"Live {live}", true, () => SetLiveCore(live));
        public virtual bool SetFloat(string cellOrTag, float value) => Execute($"SetFloat {cellOrTag}={value}", true, () => SetFloatCore(cellOrTag, value));
        public virtual bool SetInteger(string cellOrTag, int value) => Execute($"SetInteger {cellOrTag}={value}", true, () => SetIntegerCore(cellOrTag, value));
        public virtual bool SetString(string cellOrTag, string value) => Execute($"SetString {cellOrTag}={value}", true, () => SetStringCore(cellOrTag, value));
        public virtual bool SetCheckBox(string cellOrTag, bool value) => Execute($"SetCheckBox {cellOrTag}={value}", true, () => SetCheckBoxCore(cellOrTag, value));
        public virtual bool SetListBoxIndex(string cellOrTag, int index) => Execute($"SetListBoxIndex {cellOrTag}={index}", true, () => SetListBoxIndexCore(cellOrTag, index));
        public virtual bool ClickButton(string cellOrTag) => Execute($"ClickButton {cellOrTag}", true, () => ClickButtonCore(cellOrTag));
        public virtual bool LoadJob(string fileName) => Execute($"LoadJob {fileName}", true, () => LoadJobCore(fileName), JobCallTimeoutMs);
        public virtual bool SaveJob(string fileName) => Execute($"SaveJob {fileName}", true, () => SaveJobCore(fileName), JobCallTimeoutMs);

        public virtual string? GetCellText(string cellOrTag)
        {
            string? text = null;
            return Execute($"GetCellText {cellOrTag}", false, () => GetCellTextCore(cellOrTag, out text)) ? text : null;
        }

        public virtual string[] GetJobFiles()
        {
            string[] files = Array.Empty<string>();
            return Execute("GetJobFiles", false, () => GetJobFilesCore(out files)) ? files : Array.Empty<string>();
        }

        public void Dispose()
        {
            Disconnect();
            _reconnectTimer?.Dispose();
            if (_loop.IsValueCreated) _loop.Value.Dispose();
            GC.SuppressFinalize(this);
        }
        #endregion

        #region Auto tune
        public InSightTuneResult AutoTune(string tag, IReadOnlyList<float> values, int readsPerStep, int readTimeoutMs,
            string? qualityTag = null, IProgress<InSightTuneStep>? progress = null, CancellationToken token = default)
        {
            var steps = new List<InSightTuneStep>();
            if (values.Count == 0 || readsPerStep <= 0) return TuneFailed(tag, null, steps, "AutoTune: nothing to test");
            if (IsLive) SetLive(false);

            float? original = float.TryParse(GetCellText(tag), NumberStyles.Float, CultureInfo.InvariantCulture, out float current) ? current : null;

            try
            {
                foreach (float value in values)
                {
                    token.ThrowIfCancellationRequested();
                    if (SetFloat(tag, value) == false) return TuneFailed(tag, original, steps, LastError);

                    int ok = 0;
                    double qualitySum = 0;
                    int qualityCount = 0;
                    for (int i = 0; i < readsPerStep; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (Read(readTimeoutMs, out _) == false) continue;

                        ok++;
                        if (string.IsNullOrEmpty(qualityTag) == false
                            && double.TryParse(GetCellText(qualityTag), NumberStyles.Float, CultureInfo.InvariantCulture, out double quality))
                        {
                            qualitySum += quality;
                            qualityCount++;
                        }
                    }

                    var step = new InSightTuneStep(value, readsPerStep, ok, qualityCount > 0 ? qualitySum / qualityCount : null);
                    steps.Add(step);
                    progress?.Report(step);
                }
            }
            catch (OperationCanceledException)
            {
                return TuneFailed(tag, original, steps, "AutoTune cancelled");
            }

            int bestOk = steps.Max(s => s.Ok);
            if (bestOk == 0) return TuneFailed(tag, original, steps, $"AutoTune {tag}: no code read at any value");

            InSightTuneStep best = PickBestStep(steps, bestOk);
            if (SetFloat(tag, best.Value) == false) return TuneFailed(tag, original, steps, LastError);

            string message = $"AutoTune {tag} = {best.Value.ToString(CultureInfo.InvariantCulture)} ({best.Ok}/{best.Reads} read)";
            _log.Info(message);
            return new InSightTuneResult(true, best.Value, steps, message);
        }

        private InSightTuneResult TuneFailed(string tag, float? original, List<InSightTuneStep> steps, string message)
        {
            if (original.HasValue) SetFloat(tag, original.Value);
            Fail(message);
            return new InSightTuneResult(false, original ?? float.NaN, steps, message);
        }

        private static InSightTuneStep PickBestStep(List<InSightTuneStep> steps, int bestOk)
        {
            List<int> good = Enumerable.Range(0, steps.Count).Where(i => steps[i].Ok == bestOk).ToList();
            if (good.Any(i => steps[i].Quality.HasValue)) return good.Select(i => steps[i]).OrderByDescending(s => s.Quality ?? double.MinValue).First();

            int runStart = good[0], runLength = 1, bestStart = good[0], bestLength = 1;
            for (int k = 1; k < good.Count; k++)
            {
                if (good[k] == good[k - 1] + 1)
                {
                    runLength++;
                }
                else
                {
                    runStart = good[k];
                    runLength = 1;
                }

                if (runLength > bestLength)
                {
                    bestStart = runStart;
                    bestLength = runLength;
                }
            }

            return steps[bestStart + bestLength / 2];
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
        private bool Execute(string action, bool logSuccess, Func<bool> work, int timeoutMs = CallTimeoutMs)
        {
            try
            {
                return _loop.Value.Invoke(() => Run(action, logSuccess, work), timeoutMs);
            }
            catch (TimeoutException ex)
            {
                return Fail($"{action}: {ex.Message}");
            }
        }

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
                return Fail($"{action}: {ex.GetBaseException().Message}");
            }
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
                Execute($"Reconnect {Host}", true, () => ConnectCore(), ConnectCallTimeoutMs);
            }
            finally
            {
                Interlocked.Exchange(ref _reconnecting, 0);
            }
        }

        private bool TagCacheExpired => Environment.TickCount64 - _tagsLoadedAt > TagReloadIntervalMs;

        private static bool IsMissingSdk(Exception ex)
        {
            return ex is FileNotFoundException or FileLoadException or TypeLoadException
                && ex.Message.Contains("Cognex", StringComparison.OrdinalIgnoreCase);
        }

        private static Assembly? ResolveCognexAssembly(AssemblyLoadContext context, AssemblyName name)
        {
            if (name.Name == null || name.Name.StartsWith("Cognex.", StringComparison.Ordinal) == false) return null;
            if (name.Name.EndsWith(".resources", StringComparison.Ordinal)) return null;

            string? file = FindAssemblyFile(name);
            return file == null ? null : context.LoadFromAssemblyPath(file);
        }

        private static string? FindAssemblyFile(AssemblyName name)
        {
            string version = name.Version?.ToString() ?? string.Empty;

            foreach (string folder in AssemblyFolders)
            {
                string assemblyFolder = Path.Combine(folder, name.Name!);
                if (Directory.Exists(assemblyFolder) == false) continue;

                string? file = Directory.GetFiles(assemblyFolder, name.Name + ".dll", SearchOption.AllDirectories)
                    .Where(f => version.Length == 0 || Path.GetFileName(Path.GetDirectoryName(f))!.Contains(version + "_"))
                    .OrderByDescending(f => f)
                    .FirstOrDefault();
                if (file != null) return file;
            }

            return null;
        }
        #endregion

#if INSIGHT_SDK
        #region In-Sight SDK
        private CvsInSight InSight => (CvsInSight)_insight!;

        private bool ConnectCore()
        {
            ReleaseSession();
            _wantConnected = true;
            StartReconnect();

            using (var probe = new TcpClient())
            {
                if (probe.ConnectAsync(Host, InSightPort).Wait(ProbeTimeoutMs) == false)
                {
                    return Fail($"Connect {Host}: no answer on port {InSightPort} within {ProbeTimeoutMs} ms");
                }
            }

            var insight = new CvsInSight();
            try
            {
                insight.Connect(Host, User, Password, ForceConnect, false);
            }
            catch (CvsSensorAlreadyConnectedException)
            {
                insight.Dispose();
                return Fail($"Connect {Host}: the sensor already has another connection (In-Sight Explorer?), close it or set ForceConnect");
            }
            catch
            {
                insight.Dispose();
                throw;
            }

            insight.ResultsChanged += OnResultsChanged;
            insight.StateChanged += OnStateChanged;
            insight.LiveAcquisitionChanged += OnLiveAcquisitionChanged;
            insight.LoadCompleted += OnLoadCompleted;
            _insight = insight;
            _tagLocations.Clear();
            RefreshState();
            return true;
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
            if (_insight != null)
            {
                InSight.ResultsChanged -= OnResultsChanged;
                InSight.StateChanged -= OnStateChanged;
                InSight.LiveAcquisitionChanged -= OnLiveAcquisitionChanged;
                InSight.LoadCompleted -= OnLoadCompleted;
                try
                {
                    InSight.Disconnect();
                }
                finally
                {
                    InSight.Dispose();
                    _insight = null;
                    _tagLocations.Clear();
                }
            }

            SetState(false, false, false);
        }

        private void RefreshState()
        {
            if (_insight == null)
            {
                SetState(false, false, false);
                return;
            }

            CvsInSightState state = InSight.State;
            SetState(state != CvsInSightState.NotConnected, state == CvsInSightState.Online, InSight.LiveAcquisition);
        }

        private bool TriggerCore()
        {
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            InSight.ManualAcquire();
            return true;
        }

        private bool GetFirmwareCore()
        {
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            OnRawDataReceived(InSight.Sensor.Version.ToString());
            return true;
        }

        private bool SetOnlineCore(bool online)
        {
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            InSight.SoftOnline = online;
            RefreshState();
            return true;
        }

        private bool SetLiveCore(bool live)
        {
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            InSight.LiveAcquisition = live;
            RefreshState();
            return true;
        }

        private bool SetFloatCore(string cellOrTag, float value)
        {
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;

            InSight.SetFloat(location, value);
            return true;
        }

        private bool SetIntegerCore(string cellOrTag, int value)
        {
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;

            InSight.SetInteger(location, value);
            return true;
        }

        private bool SetStringCore(string cellOrTag, string value)
        {
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;

            InSight.SetString(location, value);
            return true;
        }

        private bool SetCheckBoxCore(string cellOrTag, bool value)
        {
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;

            InSight.SetCheckBox(location, value);
            return true;
        }

        private bool SetListBoxIndexCore(string cellOrTag, int index)
        {
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;

            InSight.SetListBoxIndex(location, index);
            return true;
        }

        private bool ClickButtonCore(string cellOrTag)
        {
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;

            InSight.ClickButton(location);
            return true;
        }

        private bool GetCellTextCore(string cellOrTag, out string? text)
        {
            text = null;
            if (TryLocate(cellOrTag, out CvsCellLocation location) == false) return false;
            if (InSight.Results == null) return Fail("No results yet: trigger once");

            text = InSight.Results.Cells[location]?.Text ?? string.Empty;
            return true;
        }

        private bool GetJobFilesCore(out string[] files)
        {
            files = Array.Empty<string>();
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            files = InSight.File.GetFileList().Where(f => f.EndsWith(".job", StringComparison.OrdinalIgnoreCase)).ToArray();
            return true;
        }

        private bool LoadJobCore(string fileName)
        {
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            InSight.File.LoadJobFile(fileName);
            _tagLocations.Clear();
            RefreshState();
            return true;
        }

        private bool SaveJobCore(string fileName)
        {
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            InSight.File.SaveJobFile(fileName);
            return true;
        }

        private bool TryLocate(string cellOrTag, out CvsCellLocation location)
        {
            location = default;
            if (_insight == null || _isConnected == false) return Fail(NotConnected);

            if (CellAddress.IsMatch(cellOrTag))
            {
                location = new CvsCellLocation(cellOrTag);
                return true;
            }

            if (_tagLocations.Count == 0 || (_tagLocations.ContainsKey(cellOrTag) == false && TagCacheExpired))
            {
                _tagLocations.Clear();
                CvsSymbolicTagCollection tags = InSight.GetSymbolicTagCollection();
                for (int i = 0; i < tags.Count; i++) _tagLocations[tags[i].Name] = tags[i].Location;
                _tagsLoadedAt = Environment.TickCount64;
            }

            if (_tagLocations.TryGetValue(cellOrTag, out object? found))
            {
                location = (CvsCellLocation)found;
                return true;
            }

            return Fail($"{cellOrTag}: no such cell or symbolic tag in the job");
        }

        private void OnStateChanged(object? sender, CvsStateChangedEventArgs e)
        {
            bool connected = e.State != CvsInSightState.NotConnected;
            SetState(connected, e.State == CvsInSightState.Online, connected && _insight != null && InSight.LiveAcquisition);
            if (connected == false) Fail($"{Host}: connection lost ({e.Reason})");
        }

        private void OnLiveAcquisitionChanged(object? sender, EventArgs e)
        {
            RefreshState();
        }

        private void OnLoadCompleted(object? sender, CvsLoadCompletedEventArgs e)
        {
            _tagLocations.Clear();
        }

        private void OnResultsChanged(object? sender, EventArgs e)
        {
            try
            {
                CvsResultSet? results = InSight.Results;
                if (results == null) return;

                if (ImageReceived != null && results.Image != null && results.HasNewlyAcquiredImage)
                {
                    ImageReceived.Invoke(this, ToImage(results));
                }

                if (results.HasNewlyAcquiredImage && InSight.LiveAcquisition == false && ResultTag.Length > 0)
                {
                    string barcode = TryLocate(ResultTag, out CvsCellLocation location) ? (results.Cells[location]?.Text ?? string.Empty).Trim() : string.Empty;
                    OnReadCompleted(new BarcodeReadResult(results.Id, barcode.Length > 0, barcode, DateTime.Now));
                    if (barcode.Length > 0)
                    {
                        OnRawDataReceived(barcode);
                        OnBarcodeReceived(barcode);
                    }
                }
            }
            catch (Exception ex)
            {
                Fail($"Results: {ex.GetBaseException().Message}");
            }
            finally
            {
                if (_insight != null) InSight.AcceptUpdate();
            }
        }

        private BarcodeImage ToImage(CvsResultSet results)
        {
            CvsImage image = results.Image;
            using Bitmap source = image.ToBitmap();
            List<CvsGraphic> graphics = DrawGraphics ? results.Graphics.Items.Where(g => g.IsAlwaysShown).ToList() : new List<CvsGraphic>();

            if (graphics.Count == 0 && source.PixelFormat == PixelFormat.Format8bppIndexed)
            {
                return BarcodeImageConverter.FromBitmap(source);
            }

            using var color = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (Graphics canvas = Graphics.FromImage(color))
            {
                canvas.DrawImage(source, 0, 0, source.Width, source.Height);
                float scale = image.ResolutionScale > 0 ? 1f / image.ResolutionScale : 1f;
                canvas.ScaleTransform(scale, scale);
                canvas.TranslateTransform(-image.StartColumn, -image.StartRow);
                foreach (CvsGraphic graphic in graphics) DrawGraphic(canvas, graphic, scale);
            }

            return BarcodeImageConverter.FromBitmap(color);
        }

        private static void DrawGraphic(Graphics canvas, CvsGraphic graphic, float scale)
        {
            using var pen = new Pen(graphic.Color, 2f / scale);
            using var brush = new SolidBrush(graphic.Color);
            using var font = new Font(FontFamily.GenericSansSerif, 12f / scale);

            switch (graphic)
            {
                case CvsGraphicRegion region:
                    canvas.DrawPolygon(pen, Box(region.Location, region.Width, region.Height, region.Angle));
                    DrawLabel(canvas, graphic.Label, region.Location, font, brush);
                    break;
                case CvsGraphicFilledBox box:
                    canvas.DrawPolygon(pen, Box(box.Location, box.Width, box.Height, box.Angle));
                    DrawLabel(canvas, graphic.Label, box.Location, font, brush);
                    break;
                case CvsGraphicPolygon polygon when polygon.Points.Length > 1:
                    canvas.DrawPolygon(pen, polygon.Points.Select(ToPoint).ToArray());
                    break;
                case CvsGraphic4Side side:
                    canvas.DrawPolygon(pen, new[] { ToPoint(side.Point0), ToPoint(side.Point1), ToPoint(side.Point2), ToPoint(side.Point3) });
                    break;
                case CvsGraphicLine line:
                    canvas.DrawLine(pen, ToPoint(line.StartPoint), ToPoint(line.EndPoint));
                    break;
                case CvsGraphicCircle circle:
                    canvas.DrawEllipse(pen, circle.Center.Column - circle.Radius, circle.Center.Row - circle.Radius, circle.Radius * 2, circle.Radius * 2);
                    break;
                case CvsGraphicCross cross:
                    DrawCross(canvas, pen, cross.Center, cross.Width, cross.Height, cross.Angle);
                    break;
                case CvsGraphicPoint point:
                    DrawCross(canvas, pen, point.Location, 10f / scale, 10f / scale, 0f);
                    break;
                case CvsGraphicText text:
                    DrawLabel(canvas, graphic.Label, text.Location, font, brush);
                    break;
            }
        }

        private static PointF ToPoint(CvsImageLocation location) => new PointF(location.Column, location.Row);

        private static PointF[] Box(CvsImageLocation origin, float width, float height, float angleDegrees)
        {
            double angle = angleDegrees * Math.PI / 180.0;
            var u = new PointF((float)Math.Cos(angle), (float)-Math.Sin(angle));
            var v = new PointF((float)Math.Sin(angle), (float)Math.Cos(angle));
            PointF o = ToPoint(origin);
            return new[]
            {
                o,
                new PointF(o.X + width * u.X, o.Y + width * u.Y),
                new PointF(o.X + width * u.X + height * v.X, o.Y + width * u.Y + height * v.Y),
                new PointF(o.X + height * v.X, o.Y + height * v.Y),
            };
        }

        private static void DrawCross(Graphics canvas, Pen pen, CvsImageLocation center, float width, float height, float angleDegrees)
        {
            double angle = angleDegrees * Math.PI / 180.0;
            PointF c = ToPoint(center);
            float ux = (float)Math.Cos(angle), uy = (float)-Math.Sin(angle);
            float vx = (float)Math.Sin(angle), vy = (float)Math.Cos(angle);
            canvas.DrawLine(pen, c.X - ux * width / 2, c.Y - uy * width / 2, c.X + ux * width / 2, c.Y + uy * width / 2);
            canvas.DrawLine(pen, c.X - vx * height / 2, c.Y - vy * height / 2, c.X + vx * height / 2, c.Y + vy * height / 2);
        }

        private static void DrawLabel(Graphics canvas, string? label, CvsImageLocation location, Font font, Brush brush)
        {
            if (string.IsNullOrEmpty(label)) return;

            canvas.DrawString(label, font, brush, ToPoint(location));
        }
        #endregion
#else
        #region No In-Sight SDK
        private bool ConnectCore() => Fail(NoSdkBuild);
        private bool DisconnectCore() => true;
        private bool TriggerCore() => Fail(NoSdkBuild);
        private bool GetFirmwareCore() => Fail(NoSdkBuild);
        private bool SetOnlineCore(bool online) => Fail(NoSdkBuild);
        private bool SetLiveCore(bool live) => Fail(NoSdkBuild);
        private bool SetFloatCore(string cellOrTag, float value) => Fail(NoSdkBuild);
        private bool SetIntegerCore(string cellOrTag, int value) => Fail(NoSdkBuild);
        private bool SetStringCore(string cellOrTag, string value) => Fail(NoSdkBuild);
        private bool SetCheckBoxCore(string cellOrTag, bool value) => Fail(NoSdkBuild);
        private bool SetListBoxIndexCore(string cellOrTag, int index) => Fail(NoSdkBuild);
        private bool ClickButtonCore(string cellOrTag) => Fail(NoSdkBuild);
        private bool LoadJobCore(string fileName) => Fail(NoSdkBuild);
        private bool SaveJobCore(string fileName) => Fail(NoSdkBuild);

        private bool GetCellTextCore(string cellOrTag, out string? text)
        {
            text = null;
            return Fail(NoSdkBuild);
        }

        private bool GetJobFilesCore(out string[] files)
        {
            files = Array.Empty<string>();
            return Fail(NoSdkBuild);
        }
        #endregion
#endif
    }
}
