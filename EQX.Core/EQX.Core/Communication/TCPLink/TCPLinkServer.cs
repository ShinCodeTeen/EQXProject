using System.Net;
using System.Net.Sockets;

namespace EQX.Core.Communication.TCPLink
{
    public class TCPLinkServer : TCPLinkBase
    {
        private readonly IPAddress _localAddress;
        private readonly int _port;
        private TcpListener? _listener;

        public TCPLinkServer(int id, string name, int port, IPAddress? localAddress = null)
            : base(id, name)
        {
            _port = port;
            _localAddress = localAddress ?? IPAddress.Any;
        }

        public bool IsListening => _listener != null;

        public int Port => (_listener?.LocalEndpoint as IPEndPoint)?.Port ?? _port;

        public override bool Connect()
        {
            if (_listener != null) return true;

            try
            {
                var listener = new TcpListener(_localAddress, _port);
                listener.Start();
                _listener = listener;
                _log.Info($"Listening on {listener.LocalEndpoint}");

                new Thread(() => AcceptLoop(listener)) { IsBackground = true, Name = $"{Name} accept" }.Start();
                return true;
            }
            catch (SocketException ex)
            {
                Fail($"Listen on {_localAddress}:{_port} failed: {ex.Message}", ex);
                return false;
            }
        }

        public override bool Disconnect()
        {
            _listener?.Stop();
            _listener = null;
            return base.Disconnect();
        }

        private void AcceptLoop(TcpListener listener)
        {
            try
            {
                while (true) Attach(listener.AcceptSocket());
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                _log.Info($"Stopped listening: {ex.Message}");
            }
        }
    }
}
