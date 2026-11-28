using EQX.Core.Device.Sensor3D;
using GoPxLSdk;
using GoPxLSdk.GoGdpMsg;
using log4net;
using Newtonsoft.Json.Linq;
using System.Net;

namespace EQX.Device.Sensor3D.Gocator
{
    public class Gocator5504 : Sensor3DBase, IDisposable
    {
        #region Constants
        public const ushort DefaultControlPort = 3600;

        private const string TriggerPath = "/scan/engines/LMIConfocalLineProfiler/scanners/scanner-0/actions/trigger";
        private const string JobsPath = "/jobs";
        private const string LoadJobPath = "/jobs/commands/load";
        private const string LoadedJobKey = "loadedJob";

        private const int RestTimeoutMs = 3000;
        private const int LoadJobTimeoutMs = 30000;
        #endregion

        #region Fields
        private readonly IPAddress _ipAddress;
        private readonly ushort _controlPort;
        private readonly ILog _log;
        private readonly object _lock = new object();
        private GoSystem? _system;
        private GoGdpClient? _gdpClient;
        #endregion

        #region Properties
        public override bool IsConnected => _system?.IsConnected == true && _gdpClient?.IsConnected == true;
        #endregion

        #region Constructor
        public Gocator5504(int id, string name, IPAddress ipAddress, ushort controlPort = DefaultControlPort) : base(id, name)
        {
            _ipAddress = ipAddress;
            _controlPort = controlPort;
            _log = LogManager.GetLogger(Name);
        }
        #endregion

        #region Connection
        public override bool Connect()
        {
            if (IsConnected) return true;

            bool result = Execute("Connect", () =>
            {
                _system = new GoSystem(_ipAddress, _controlPort);
                _system.Connect();
                LoadedJob = _system.Client().Read(JobsPath).GetResponse(RestTimeoutMs).Payload[LoadedJobKey]?.Value<string>() ?? string.Empty;
                IsRunning = _system.RunningState() == GoSystem.State.Running;

                _gdpClient = new GoGdpClient();
                _gdpClient.Connect(_system.Address, _system.GdpPort());
                _gdpClient.ReceiveDataAsync(OnData);
            });

            if (result == false)
            {
                try
                {
                    CloseConnection();
                }
                catch (Exception ex)
                {
                    _log.Warn("Close after failed connect", ex);
                }
            }

            return result;
        }

        public override bool Disconnect()
        {
            return Execute("Disconnect", CloseConnection);
        }
        #endregion

        #region Control
        public override bool Start()
        {
            return IsConnected && Execute("Start", () =>
            {
                _system!.Start();
                IsRunning = true;
            });
        }

        public override bool Stop()
        {
            return IsConnected && Execute("Stop", () =>
            {
                _system!.Stop();
                IsRunning = false;
            });
        }

        public override bool Trigger()
        {
            return IsRunning && Execute("Trigger", () => _system!.Client().Call(TriggerPath).CheckResponse(RestTimeoutMs));
        }
        #endregion

        #region Job
        public override bool LoadJob(string jobName)
        {
            if (IsConnected == false) return false;

            bool wasRunning = IsRunning;

            if (wasRunning && Stop() == false) return false;

            if (Execute($"LoadJob {jobName}", () =>
                {
                    _system!.Client().Call(LoadJobPath, new JObject { ["name"] = jobName }).CheckResponse(LoadJobTimeoutMs);
                    LoadedJob = jobName;
                }) == false)
            {
                return false;
            }

            return wasRunning == false || Start();
        }
        #endregion

        #region Data
        private void OnData(GoDataSet dataSet)
        {
            try
            {
                for (int i = 0; i < dataSet.Count; i++)
                {
                    switch (dataSet.GdpMsgAt(i))
                    {
                        case GoGdpMeasurement measurement:
                            OnMeasurementReceived(new Sensor3DMeasurement
                            {
                                FrameIndex = measurement.DataSetId,
                                Id = measurement.GdpId,
                                Value = measurement.Value,
                                IsPass = measurement.Decision == 1,
                            });
                            break;

                        case GoGdpNull nullMsg:
                            OnMeasurementReceived(new Sensor3DMeasurement
                            {
                                FrameIndex = nullMsg.DataSetId,
                                Id = nullMsg.GdpId,
                                Value = double.NaN,
                            });
                            break;

                        case GoGdpProfileUniform profile:
                            OnProfileReceived(new Sensor3DSurface
                            {
                                FrameIndex = profile.DataSetId,
                                Width = (int)profile.Width,
                                Length = 1,
                                XResolution = profile.Resolution.X,
                                ZResolution = profile.Resolution.Z,
                                XOffset = profile.Offset.X,
                                ZOffset = profile.Offset.Z,
                                Ranges = profile.Ranges,
                            });
                            break;

                        case GoGdpSurfaceUniform surface:
                            OnSurfaceReceived(new Sensor3DSurface
                            {
                                FrameIndex = surface.DataSetId,
                                Width = (int)surface.Width,
                                Length = (int)surface.Length,
                                XResolution = surface.Resolution.X,
                                YResolution = surface.Resolution.Y,
                                ZResolution = surface.Resolution.Z,
                                XOffset = surface.Offset.X,
                                YOffset = surface.Offset.Y,
                                ZOffset = surface.Offset.Z,
                                Ranges = Flatten(surface.Ranges),
                            });
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                LastError = $"Receive data failed: {ex.Message}";
                _log.Error(LastError, ex);
            }
        }

        private static short[] Flatten(short[,] ranges)
        {
            short[] flat = new short[ranges.Length];
            Buffer.BlockCopy(ranges, 0, flat, 0, flat.Length * sizeof(short));
            return flat;
        }
        #endregion

        #region Private
        private bool Execute(string action, Action call)
        {
            lock (_lock)
            {
                try
                {
                    call();
                    LastError = string.Empty;
                    _log.Info(action);
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = $"{action} failed: {ex.Message}";
                    _log.Error(LastError, ex);
                    return false;
                }
            }
        }

        private void CloseConnection()
        {
            _gdpClient?.Close();
            _gdpClient = null;
            IsRunning = false;
            _system?.Disconnect();
            _system = null;
        }

        public void Dispose()
        {
            Disconnect();
            GC.SuppressFinalize(this);
        }
        #endregion
    }
}
