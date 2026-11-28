using NModbus;
using System.Net.Sockets;

namespace EQX.Core.Communication.Modbus
{
    public class ModbusTcpCommunication : ModbusCommunicationBase
    {
        public override bool IsConnected => ModbusMaster != null && _tcpClient?.Connected == true;

        /// <summary>How long Connect waits for the device, in ms. TcpClient alone waits ~20 s for an unreachable IP.</summary>
        public int ConnectTimeout { get; set; } = 3000;

        /// <summary>Answer timeout per attempt, in ms. Without it the socket waits forever.</summary>
        public int ReadTimeout { get; set; } = 1000;

        public int WriteTimeout { get; set; } = 1000;

        /// <summary>Extra attempts NModbus makes before a request fails.</summary>
        public int Retries { get; set; } = 1;

        private readonly string _ipAddress;
        private readonly int _port;
        private TcpClient? _tcpClient;
        public ModbusTcpCommunication(string ipAddress = "127.0.0.1", int port = 502)
        {
            _ipAddress = ipAddress;
            _port = port;
        }

        protected override string BusName => $"{_ipAddress}:{_port}";

        public override bool Connect()
        {
            lock (SyncRoot)
            {
                ResetSlaveStates();
                try
                {
                    Disconnect();

                    _tcpClient = new TcpClient();
                    if (_tcpClient.ConnectAsync(_ipAddress, _port).Wait(ConnectTimeout) == false)
                    {
                        Log.Warn($"Connect {BusName} timed out after {ConnectTimeout} ms.");
                        Disconnect();
                        return false;
                    }

                    var factory = new ModbusFactory();
                    ModbusMaster = factory.CreateMaster(_tcpClient);
                    ModbusMaster.Transport.ReadTimeout = ReadTimeout;
                    ModbusMaster.Transport.WriteTimeout = WriteTimeout;
                    ModbusMaster.Transport.Retries = Retries;

                    return true;
                }
                catch (Exception ex)
                {
                    Log.Warn($"Connect {BusName} failed: {ex.GetBaseException().Message}");
                    Disconnect();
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
                    _tcpClient?.Close();
                    return true;
                }
                catch
                {
                    return false;
                }
                finally
                {
                    _tcpClient = null;
                    ModbusMaster = null;
                }
            }
        }
    }
}
