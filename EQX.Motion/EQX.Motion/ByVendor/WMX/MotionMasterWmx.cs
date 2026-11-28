using System.Diagnostics;
using WMX3ApiCLR;
using Wmx = EQX.ThirdParty.WMX;

namespace EQX.Motion.ByVendor.WMX
{
    public class MotionMasterWmx : MotionMasterBase
    {
        #region Properties
        private readonly Wmx.WMX3Api _api = new Wmx.WMX3Api();
        public WMX3ApiCLR.WMX3Api RawApi => _api.InstanceRaw;
        private readonly Wmx.CoreMotionApi _motion;
        private readonly Wmx.IOApi _io;
        private readonly object _ioLock = new object();
        private readonly CancellationTokenSource _statusCancellation = new CancellationTokenSource();
        private CoreMotionStatus _status = new CoreMotionStatus();
        private EngineStatus _engineStatus = new EngineStatus();
        private readonly string _wmxRuntimeFolder;
        private bool _isOpen;
        private AdvancedMotion? _advMotion;
        private readonly HashSet<int> _createdSplineChannels = new HashSet<int>();
        private readonly object _splineLock = new object();
        private readonly Dictionary<int, (int MasterAxisId, int SlaveAxisId)> _activeECamChannels = new();
        private readonly object _ecamLock = new object();
        internal Wmx.CoreMotionApi Motion => _motion;
        #endregion

        #region Constructor
        public MotionMasterWmx(string wmxRuntimeFolder)
        {
            if (string.IsNullOrWhiteSpace(wmxRuntimeFolder))
                throw new ArgumentException("WMX runtime folder is required.", nameof(wmxRuntimeFolder));

            _wmxRuntimeFolder = wmxRuntimeFolder;
            _motion = new Wmx.CoreMotionApi(_api);
            _io = new Wmx.IOApi(_api);

            _ = Task.Run(async () =>
            {
                while (_statusCancellation.IsCancellationRequested == false)
                {
                    try
                    {
                        if (_isOpen)
                            _motion.GetStatus(ref _status);
                    }
                    catch
                    {
                    }

                    await Task.Delay(10, _statusCancellation.Token).ConfigureAwait(false);
                }
            }, _statusCancellation.Token);
        }
        internal bool GetAxisStatus(int axis, out CoreMotionAxisStatus status)
        {
            CoreMotionAxisStatus[]? axes = _status.AxesStatus;
            if (_isOpen == false || axes == null || axis < 0 || axis >= axes.Length)
            {
                status = default!;
                return false;
            }

            status = axes[axis];
            return true;
        }
        #endregion

        #region Connection
        public override bool IsConnected => _isOpen;
        public override bool Connect()
        {
            if (_isOpen) return true;
            if (!Directory.Exists(_wmxRuntimeFolder))
            {
                return false;
            }
            const uint waitMilliseconds = 10000;
            try
            {
                if (!_api.IsDeviceValid())
                {
                    int createRes = _api.CreateDevice(_wmxRuntimeFolder, DeviceType.DeviceTypeNormal, waitMilliseconds);
                    if (createRes != ErrorCode.None)
                    {
                        return false;
                    }
                    _api.SetDeviceName("WMXMaster");
                }
                _api.GetEngineStatus(ref _engineStatus);
                if (_engineStatus.State == EngineState.Communicating)
                {
                    _isOpen = true;
                    return true;
                }
                int commRes = _api.StartCommunication(waitMilliseconds);
                _api.GetEngineStatus(ref _engineStatus);
                if (commRes == ErrorCode.None && _engineStatus.State == EngineState.Communicating)
                {
                    _isOpen = true;
                    return true;
                }
                _api.CloseDevice();
                _isOpen = false;
                return false;
            }
            catch (Exception ex)
            {
                try
                {
                    if (_api.IsDeviceValid())
                    {
                        _api.CloseDevice();
                    }
                }
                catch { }
                _isOpen = false;
                return false;
            }
        }

        public override bool Disconnect()
        {
            if (_isOpen == false) return true;

            bool ecamStopped = StopECam();
            _isOpen = false;
            lock (_splineLock)
            {
                _createdSplineChannels.Clear();
                _advMotion = null;
            }
            int stopResult = _api.StopCommunication();
            Thread.Sleep(5000);
            int closeResult = _api.CloseDevice();
            Thread.Sleep(5000);
            _api.Dispose();
            return ecamStopped && stopResult == ErrorCode.None && closeResult == ErrorCode.None;
        }
        #endregion

        #region Input/Output
        public bool GetInput(int logicalIndex, out bool value)
        {
            return ReadBit(logicalIndex, true, out value);
        }

        public bool GetOutput(int logicalIndex, out bool value)
        {
            return ReadBit(logicalIndex, false, out value);
        }

        public bool SetOutput(int logicalIndex, bool value)
        {
            if (_isOpen == false || logicalIndex < 0) return false;

            int address = logicalIndex / 8;
            int bit = logicalIndex % 8;
            byte rawValue = value ? (byte)1 : (byte)0;

            lock (_ioLock)
            {
                return _io.SetOutBit(address, bit, rawValue) == ErrorCode.None;
            }
        }

        public bool GetAnalogInput(int byteAddress, out short value)
        {
            return ReadAnalogData(byteAddress, true, out value);
        }

        public bool GetAnalogOutput(int byteAddress, out short value)
        {
            return ReadAnalogData(byteAddress, false, out value);
        }

        public bool SetAnalogOutput(int byteAddress, short value)
        {
            if (_isOpen == false || byteAddress < 0)
            {
                return false;
            }

            lock (_ioLock)
            {
                if (!_io.IsDeviceValid()) return false;
                return _io.SetOutAnalogDataShort(byteAddress, value) == ErrorCode.None;
            }
        }
        private bool ReadBit(int logicalIndex, bool input, out bool value)
        {
            value = false;
            if (_isOpen == false || logicalIndex < 0) return false;

            int address = logicalIndex / 8;
            int bit = logicalIndex % 8;
            byte rawValue = 0;

            lock (_ioLock)
            {
                int result = input
                    ? _io.GetInBit(address, bit, ref rawValue)
                    : _io.GetOutBit(address, bit, ref rawValue);
                if (result != ErrorCode.None) return false;
            }

            value = rawValue != 0;
            return true;
        }

        private bool ReadAnalogData(int byteAddress, bool input, out short value)
        {
            value = 0;
            if (_isOpen == false || byteAddress < 0) return false;

            short rawValue = 0;
            lock (_ioLock)
            {
                if (!_io.IsDeviceValid()) return false;
                int result = input
                    ? _io.GetInAnalogDataShort(byteAddress, ref rawValue)
                    : _io.GetOutAnalogDataShort(byteAddress, ref rawValue);
                if (result != ErrorCode.None) return false;
            }

            value = rawValue;
            return true;
        }
        #endregion

        #region Motion
        private AdvancedMotion? GetAdvMotion()
        {
            if (_advMotion == null && _isOpen)
            {
                _advMotion = new AdvancedMotion(RawApi);
            }
            return _advMotion;
        }

        public void EnsureSplineBuffer(int channel, uint bufferSize)
        {
            lock (_splineLock)
            {
                if (!_createdSplineChannels.Contains(channel))
                {
                    var adv = GetAdvMotion();
                    if (adv != null)
                    {
                        adv.AdvMotion.CreateSplineBuffer(channel, bufferSize);
                        _createdSplineChannels.Add(channel);
                    }
                }
            }
        }

        public override bool StartLinearInterpolation(int[] axisIds, double[] targetPositions, double velocity, double acc, double dec)
        {
            if (_isOpen == false || axisIds == null || targetPositions == null || axisIds.Length == 0 || axisIds.Length != targetPositions.Length)
                return false;

            var linearIntplCommand = new WMX3ApiCLR.Motion.LinearIntplCommand();
            linearIntplCommand.AxisCount = (uint)axisIds.Length;
            for (int i = 0; i < axisIds.Length; i++)
            {
                linearIntplCommand.Axis[i] = axisIds[i];
                linearIntplCommand.Target[i] = targetPositions[i];
            }

            linearIntplCommand.Profile.Type = ProfileType.Trapezoidal;
            linearIntplCommand.Profile.Velocity = velocity;
            linearIntplCommand.Profile.Acc = acc;
            linearIntplCommand.Profile.Dec = dec;

            int err = _motion.StartLinearIntplPos(linearIntplCommand);
            return err == CoreMotionErrorCode.None;
        }

        public override bool StartContinuousTrajectory(int channelId, int[] axisIds, IReadOnlyList<double[]> trajectoryPositions, double velocity, double acc, double dec)
        {
            if (_isOpen == false || axisIds == null || trajectoryPositions == null || trajectoryPositions.Count == 0 || axisIds.Length == 0)
                return false;

            var advMotion = GetAdvMotion();
            if (advMotion == null)
                return false;

            EnsureSplineBuffer(channelId, (uint)Math.Max(2000, trajectoryPositions.Count + 100));

            var splineCmd = new WMX3ApiCLR.AdvMotion.ProfileSplineCommand
            {
                DimensionCount = (uint)axisIds.Length,
                Axis = axisIds,
                Profile = new WMX3ApiCLR.Profile
                {
                    Type = WMX3ApiCLR.ProfileType.Trapezoidal,
                    Velocity = velocity,
                    Acc = acc,
                    Dec = dec,
                }
            };

            var splinePoints = new WMX3ApiCLR.AdvMotion.SplinePoint[trajectoryPositions.Count];
            for (int i = 0; i < trajectoryPositions.Count; i++)
            {
                splinePoints[i] = new WMX3ApiCLR.AdvMotion.SplinePoint
                {
                    Pos = trajectoryPositions[i]
                };
            }

            int err = advMotion.AdvMotion.StartCSplinePos(channelId, splineCmd, (uint)trajectoryPositions.Count, splinePoints);
            return err == 0;
        }
        #endregion

        #region E-CAM (Electronic Camming)
        public bool IsECamEngaged
        {
            get
            {
                lock (_ecamLock)
                {
                    return _activeECamChannels.Count > 0;
                }
            }
        }

        public bool StartECam(IEnumerable<ECamTableData> camTables) => EngageECam(camTables);

        public bool EngageECam(IEnumerable<ECamTableData> camTables)
        {
            if (!_isOpen || camTables == null) return false;

            lock (_ecamLock)
            {
                var tables = camTables.ToArray();
                if (!ValidateECamTables(tables)) return false;

                var adv = GetAdvMotion();
                if (adv == null) return false;

                if (_activeECamChannels.Count > 0)
                {
                    DisengageECam();
                }

                int channel = 0;
                foreach (var table in tables)
                {
                    var ecamData = new AdvSync.ECAMData
                    {
                        MasterAxis = table.MasterAxisId,
                        SlaveAxis = table.SlaveAxisId,
                        NumPoints = (uint)table.MasterPositions.Length,
                        MasterPos = table.MasterPositions,
                        SlavePos = table.SlavePositions,
                        Options = new AdvSync.ECAMOptions
                        {
                            Type = AdvSync.ECAMType.Periodic,
                            Source = new AdvSync.ECAMSourceOptions { Type = AdvSync.ECAMSourceType.MasterCommandPos },
                            Clutch = new AdvSync.ECAMClutchOptions
                            {
                                Type = AdvSync.ECAMClutchType.SimpleCatchUp,
                                SimpleCatchUpVelocity = table.CatchUpVelocity,
                                SimpleCatchUpAcc = table.CatchUpAcceleration
                            }
                        }
                    };

                    int err = adv.AdvSync.StartECAM(channel, ecamData);
                    if (err != 0)
                    {
                        DisengageECam();
                        return false;
                    }

                    _activeECamChannels[channel] = (table.MasterAxisId, table.SlaveAxisId);
                    channel++;
                }

                return _activeECamChannels.Count == tables.Length;
            }
        }

        private static bool ValidateECamTables(IReadOnlyList<ECamTableData> tables)
        {
            if (tables.Count == 0 || tables.Count > AdvancedMotionConstants.MaxEcamChannel) return false;

            var slaveAxes = new HashSet<int>();
            foreach (var table in tables)
            {
                if (table == null || table.MasterAxisId < 0 || table.SlaveAxisId < 0
                    || table.MasterAxisId == table.SlaveAxisId || !slaveAxes.Add(table.SlaveAxisId))
                    return false;

                if (table.MasterPositions == null || table.SlavePositions == null
                    || table.MasterPositions.Length != table.SlavePositions.Length
                    || table.MasterPositions.Length < 2
                    || table.MasterPositions.Length > AdvancedMotionConstants.MaxEcamPoints)
                    return false;

                if (table.CatchUpVelocity <= 0 || table.CatchUpAcceleration <= 0)
                    return false;

                for (int i = 0; i < table.MasterPositions.Length; i++)
                {
                    if (!double.IsFinite(table.MasterPositions[i]) || !double.IsFinite(table.SlavePositions[i])
                        || (i > 0 && table.MasterPositions[i] <= table.MasterPositions[i - 1]))
                        return false;
                }

                if (Math.Abs(table.SlavePositions[^1] - table.SlavePositions[0]) > ECamTableData.PeriodicEndpointTolerance)
                    return false;
            }

            return true;
        }

        public bool StopECam() => StopECam(0);

        public bool StopECam(int timeoutMilliseconds, double velocityTolerance = 1.0)
        {
            lock (_ecamLock)
            {
                if (_activeECamChannels.Count == 0) return true;

                var masters = _activeECamChannels.Values.Select(axis => axis.MasterAxisId).Distinct();
                foreach (int master in masters)
                {
                    _motion?.Stop(master);
                }

                return DisengageECam();
            }
        }

        public bool DisengageECam()
        {
            lock (_ecamLock)
            {
                if (_activeECamChannels.Count == 0) return true;

                var adv = GetAdvMotion();
                if (adv != null)
                {
                    foreach (int channel in _activeECamChannels.Keys.ToArray())
                    {
                        adv.AdvSync.StopECAM(channel);
                    }
                }

                _activeECamChannels.Clear();
                return true;
            }
        }
        #endregion

    }
    public record ECamTableData(
        int MasterAxisId,
        int SlaveAxisId,
        double[] MasterPositions,
        double[] SlavePositions)
    {
        public const double PeriodicEndpointTolerance = 1.0;

        public double CatchUpVelocity { get; init; }

        public double CatchUpAcceleration { get; init; }
    }
}