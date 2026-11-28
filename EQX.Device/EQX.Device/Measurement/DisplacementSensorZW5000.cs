using EQX.Core.Communication;
using System.Globalization;
using System.Net;

namespace EQX.Device.Measurement
{
    /// <summary>
    /// OMRON ZW-8000/7000/5000 confocal displacement sensor over no-protocol (ASCII) Ethernet.
    /// Reference: ZW-8000/7000/5000 User's Manual for Communications Settings (Z363), "5-1 No-protocol Connection".
    ///
    /// Sensor side:
    ///  - [Ethernet communication settings] | [No-Protocol data communication setting]:
    ///    Communication type = TCP server, Port No. In = 9601, delimiter = CR (all defaults, Z363 p.122).
    ///  - Operating mode = RUN. No-protocol commands are not accepted in FUNC mode.
    ///
    /// The sensor sends measured values in nm (Z363 p.130); this class returns them in mm.
    /// </summary>
    public class DisplacementSensorZW5000 : TCPEventCommunicator
    {
        #region Constants
        /// <summary>[Port No. In] used by the sensor as TCP server (Z363 p.122).</summary>
        public const int DefaultNoProtocolPort = 9601;

        /// <summary>Task number that addresses TASK1 to TASK4 at once.</summary>
        public const int AllTasks = 4;

        private const string Delimiter = "\r";
        private const string ResponseError = "ER";
        private const string ResponseOk = "OK";

        /// <summary>Measured values are transmitted in nm (Z363 p.130).</summary>
        private const double NanometerPerMillimeter = 1_000_000.0;

        /// <summary>The sensor sends "-----------" instead of a value when it cannot measure (Z363 p.130).</summary>
        private const char NotMeasurableChar = '-';
        #endregion

        #region Properties
        /// <summary>Task read by <see cref="Trigger"/>. 0 = TASK1 ... 3 = TASK4.</summary>
        public int Task { get; set; } = 0;

        /// <summary>
        /// False when the last read answered "-----------": the sensor itself could not measure
        /// (target out of range, received light out of limits) rather than the link being broken.
        /// </summary>
        public bool IsMeasurable { get; private set; } = true;
        #endregion

        #region Constructor
        public DisplacementSensorZW5000(int index, string name, IPAddress iPAddress, int port = DefaultNoProtocolPort)
            : base(index, name, iPAddress, port)
        {
        }
        #endregion

        #region Commands
        /// <summary>MS command (Z363 p.130): reads the measured value of <see cref="Task"/>, in mm.</summary>
        public bool Trigger(out double valueMm)
        {
            valueMm = 0;

            if (SendCommand($"MS {Task}", out string response) == false) return false;

            if (response.Trim(NotMeasurableChar).Length == 0)
            {
                IsMeasurable = false;
                return false;
            }

            if (long.TryParse(response, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long nanometer) == false)
            {
                return false;
            }

            IsMeasurable = true;
            valueMm = nanometer / NanometerPerMillimeter;

            return true;
        }
        /// <summary>LD command (Z363 p.139). true puts the measurement beam out, false lights it.</summary>
        public bool SetLightOff(bool off)
        {
            return SendCommand($"LD {(off ? 1 : 0)}", out string response) && response == ResponseOk;
        }

        /// <summary>ZR command (Z363 p.136). Zero reset of the given task.</summary>
        public bool ZeroReset(int task)
        {
            return SendCommand($"ZR {task}", out string response) && response == ResponseOk;
        }
        /// <summary>BS command (Z363 p.135). <paramref name="bank"/> is the bank shown on the sensor (1 = BANK1), the command sends it 0-based.</summary>
        public bool ChangeBank(int bank)
        {
            return SendCommand($"BS {bank - 1}", out string response) && response == ResponseOk;
        }

        /// <summary>BG command (Z363 p.134). <paramref name="bankNumber"/> is the bank shown on the sensor (1 = BANK1), the reply is 0-based.</summary>
        public bool GetBank(out int bankNumber)
        {
            bankNumber = 0;
            if (SendCommand("BG", out string response) == false) return false;
            if (int.TryParse(response, NumberStyles.None, CultureInfo.InvariantCulture, out int bankIndex) == false) return false;
            bankNumber = bankIndex + 1;
            return true;
        }
        #endregion

        #region Private
        /// <summary>
        /// Sends one command and returns the reply without its delimiter.
        /// False on a broken link, on no reply within <paramref name="timeout"/>, or on "ER" (Z363 p.129).
        /// </summary>
        private bool SendCommand(string command, out string response)
        {
            response = string.Empty;

            if (IsConnected == false) return false;

            if (SendData(command + Delimiter) == false) return false;

            response = ReadTo(Delimiter).Trim();

            return response.Length > 0 && response != ResponseError;
        }
        #endregion
    }
}
