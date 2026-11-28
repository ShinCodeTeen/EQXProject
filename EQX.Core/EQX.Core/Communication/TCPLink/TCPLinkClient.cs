using System.Net;
using System.Net.Sockets;

namespace EQX.Core.Communication.TCPLink
{
    public class TCPLinkClient : TCPLinkBase
    {
        public const int ConnectTimeoutMs = 3000;

        private readonly IPAddress _ipAddress;
        private readonly int _port;

        public TCPLinkClient(int id, string name, IPAddress ipAddress, int port)
            : base(id, name)
        {
            _ipAddress = ipAddress;
            _port = port;
        }

        public override bool Connect()
        {
            if (IsConnected) return true;

            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            try
            {
                if (socket.ConnectAsync(_ipAddress, _port).Wait(ConnectTimeoutMs) == false)
                {
                    throw new TimeoutException($"No answer within {ConnectTimeoutMs} ms");
                }

                Attach(socket);
                return true;
            }
            catch (Exception ex)
            {
                socket.Dispose();
                Fail($"Connect to {_ipAddress}:{_port} failed: {ex.GetBaseException().Message}", ex);
                return false;
            }
        }
    }
}
