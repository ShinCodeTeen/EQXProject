using NModbus;
using System.IO.Ports;
using NModbus.Serial;

namespace EQX.Core.Communication.Modbus
{
    public class ModbusRTUCommunication : ModbusCommunicationBase
    {
        public override bool IsConnected => serialPort?.IsOpen == true;

        /// <summary>Answer timeout per attempt, in ms. Applied on <see cref="ModbusCommunicationBase.Connect"/>.</summary>
        public int ReadTimeout { get; set; } = 500;

        public int WriteTimeout { get; set; } = 500;

        /// <summary>Extra attempts NModbus makes before a request fails. Applied on <see cref="ModbusCommunicationBase.Connect"/>.</summary>
        public int Retries { get; set; } = 1;

        public ModbusRTUCommunication(string comPort, int baudRate = 9600, Parity parity = Parity.None, int dataBits = 8, StopBits stopBits = StopBits.One)
        {
            _comPort = comPort;
            _baudRate = baudRate;
            _parity = parity;
            _dataBits = dataBits;
            _stopBits = stopBits;
        }

        protected override string BusName => _comPort;

        public override bool Connect()
        {
            lock (SyncRoot)
            {
                ResetSlaveStates();
                try
                {
                    if (serialPort == null)
                    {
                        serialPort = new SerialPort(_comPort, _baudRate, _parity, _dataBits, _stopBits);
                    }
                    serialPort.ReadTimeout = ReadTimeout;
                    serialPort.WriteTimeout = WriteTimeout;

                    // Kiểm tra và đóng port nếu đã mở
                    if (serialPort.IsOpen)
                    {
                        serialPort.Close();
                        System.Threading.Thread.Sleep(100);
                    }

                    serialPort.Open();

                    ModbusMaster = new ModbusFactory().CreateRtuMaster(serialPort);

                    ModbusMaster.Transport.WriteTimeout = WriteTimeout;
                    ModbusMaster.Transport.ReadTimeout = ReadTimeout;
                    ModbusMaster.Transport.Retries = Retries;

                    return true;
                }
                catch (Exception ex)
                {
                    Log.Warn($"Open {_comPort} failed: {ex.Message}");
                    return false;
                }
            }
        }

        public override bool Disconnect()
        {
            lock (SyncRoot)
            {
                try
                {
                    if (serialPort == null) return true;

                    if (serialPort.IsOpen)
                    {
                        serialPort.Close();
                        System.Threading.Thread.Sleep(100);
                    }

                    serialPort.Dispose();
                    serialPort = null;
                    ModbusMaster = null;

                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        protected override void OnRequestFailed()
        {
            // Drop a late answer so the next request (maybe to another slave) does not read it as its own.
            try
            {
                if (serialPort?.IsOpen == true)
                {
                    serialPort.DiscardInBuffer();
                    serialPort.DiscardOutBuffer();
                }
            }
            catch
            {
                // The port is gone (USB unplugged); the next request reports it.
            }
        }

        #region Privates
        private readonly string _comPort;
        private readonly int _baudRate;
        private readonly Parity _parity;
        private readonly int _dataBits;
        private readonly StopBits _stopBits;

        private SerialPort serialPort;
        #endregion
    }
}
