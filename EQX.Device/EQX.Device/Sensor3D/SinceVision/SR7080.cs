using EQX.Core.Communication;
using EQX.Core.Device.Sensor3D;
using log4net;
using System.Globalization;
using System.Net;

namespace EQX.Device.Sensor3D.SinceVision
{
    public class SR7080 : Sensor3DBase, IDisposable
    {
        #region Constants
        public const int CommandPort = 19620;
        public const int OutCount = 16;
        public const int MaxProgramNumber = 63;

        private const string Delimiter = "\r";
        private const string ErrorReply = "ER";
        private const string PassJudgment = "GO";
        private const string ReadAllOutCommand = "MA,3";
        private const int FieldsPerOut = 3;
        private const double NoDataValue = -999.998;
        #endregion

        #region Fields
        private readonly TCPEventCommunicator _communicator;
        private readonly ILog _log;
        private readonly object _lock = new object();
        private ulong _frameIndex;
        #endregion

        #region Properties
        public override bool IsConnected => _communicator.IsConnected;
        #endregion

        #region Constructor
        public SR7080(int id, string name, IPAddress ipAddress, int port = CommandPort) : base(id, name)
        {
            _communicator = new TCPEventCommunicator(id, name, ipAddress, port);
            _log = LogManager.GetLogger(Name);
        }
        #endregion

        #region Connection
        public override bool Connect()
        {
            if (IsConnected) return true;

            if (_communicator.Connect() == false)
            {
                LastError = "Connect failed";
                return false;
            }

            IsRunning = false;
            LastError = string.Empty;

            if (SendCommand("PR", out string[] reply) && reply.Length > 1 && int.TryParse(reply[1], NumberStyles.None, CultureInfo.InvariantCulture, out int program))
            {
                LoadedJob = program.ToString(CultureInfo.InvariantCulture);
            }

            return true;
        }

        public override bool Disconnect()
        {
            IsRunning = false;
            return _communicator.Disconnect();
        }
        #endregion

        #region Control
        public override bool Start()
        {
            if (SendCommand("BS", out _) == false) return false;

            IsRunning = true;
            return true;
        }

        public override bool Stop()
        {
            if (SendCommand("BP", out _) == false) return false;

            IsRunning = false;
            return true;
        }

        public override bool Trigger()
        {
            return SendCommand("TG", out _);
        }
        #endregion

        #region Job
        public override bool LoadJob(string jobName)
        {
            if (int.TryParse(jobName, NumberStyles.None, CultureInfo.InvariantCulture, out int program) == false || program > MaxProgramNumber)
            {
                LastError = $"LoadJob: program number must be 0-{MaxProgramNumber}, got \"{jobName}\"";
                _log.Error(LastError);
                return false;
            }

            if (SendCommand($"PW,{program:D2}", out _) == false) return false;

            LoadedJob = program.ToString(CultureInfo.InvariantCulture);
            return true;
        }
        #endregion

        #region Measurement
        public override bool ReadMeasurements()
        {
            if (SendCommand(ReadAllOutCommand, out string[] reply) == false) return false;

            if (reply.Length != 1 + OutCount * FieldsPerOut)
            {
                LastError = $"MA: unexpected reply \"{string.Join(",", reply)}\"";
                _log.Error(LastError);
                return false;
            }

            ulong frameIndex = ++_frameIndex;

            for (int i = 0; i < OutCount; i++)
            {
                int field = 1 + i * FieldsPerOut;
                bool isNumber = double.TryParse(reply[field], NumberStyles.Float, CultureInfo.InvariantCulture, out double value);

                OnMeasurementReceived(new Sensor3DMeasurement
                {
                    FrameIndex = frameIndex,
                    Id = i + 1,
                    Value = isNumber && value > NoDataValue ? value : double.NaN,
                    IsPass = reply[field + 2] == PassJudgment,
                });
            }

            return true;
        }
        #endregion

        #region Private
        private bool SendCommand(string command, out string[] reply)
        {
            string header = command.Split(',')[0];
            string response = string.Empty;
            reply = Array.Empty<string>();

            lock (_lock)
            {
                try
                {
                    if (IsConnected && _communicator.SendData(command + Delimiter))
                    {
                        response = _communicator.ReadTo(Delimiter);
                    }
                }
                catch (Exception ex)
                {
                    _log.Error($"{header} failed", ex);
                }

                reply = response.Replace(" ", string.Empty).TrimEnd('\r', '\n').Split(',');

                if (string.Equals(reply[0], header, StringComparison.OrdinalIgnoreCase))
                {
                    LastError = string.Empty;
                    return true;
                }

                LastError = response.Length == 0 ? $"{header}: {(IsConnected ? "no reply" : "not connected")}"
                    : reply[0] == ErrorReply && reply.Length > 2 ? $"{header}: error {reply[2]} ({ErrorText(reply[2])})"
                    : $"{header}: unexpected reply \"{response.Trim()}\"";
                _log.Error(LastError);
                return false;
            }
        }

        private static string ErrorText(string code) => code switch
        {
            "11" => "timeout",
            "21" => "command error",
            "22" => "command length error",
            "31" => "state error",
            "32" => "parameter error",
            _ => "other",
        };

        public void Dispose()
        {
            Disconnect();
            GC.SuppressFinalize(this);
        }
        #endregion
    }
}
