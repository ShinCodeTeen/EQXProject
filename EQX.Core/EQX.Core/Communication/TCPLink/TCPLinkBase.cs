using EQX.Core.Common;
using log4net;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace EQX.Core.Communication.TCPLink
{
    public abstract class TCPLinkBase : IHandleConnection, IIdentifier, IDisposable
    {
        #region Constants
        public const int MaxTextLength = 16 * 1024 * 1024;

        private const int HeaderLength = 8;
        private const int KeepAliveTimeSeconds = 2;
        private const int KeepAliveIntervalSeconds = 1;
        private const int KeepAliveRetryCount = 3;
        #endregion

        #region Fields
        private readonly object _sendLock = new object();
        private readonly object _stateLock = new object();
        private NetworkStream? _stream;
        protected readonly ILog _log;
        #endregion

        #region Properties
        public int Id { get; init; }
        public string Name { get; init; }

        public virtual bool IsConnected => _stream != null;

        public int MaxDataLength { get; set; } = 1024 * 1024 * 1024;

        public string LastError { get; protected set; } = string.Empty;
        #endregion

        public event EventHandler<TCPLinkMessage>? MessageReceived;

        #region Constructor
        protected TCPLinkBase(int id, string name)
        {
            Id = id;
            Name = name;
            _log = LogManager.GetLogger(Name);
        }
        #endregion

        #region Connection
        public abstract bool Connect();

        public virtual bool Disconnect()
        {
            NetworkStream? stream;
            lock (_stateLock)
            {
                stream = _stream;
                _stream = null;
            }

            stream?.Dispose();
            return true;
        }

        protected void Attach(Socket socket)
        {
            socket.NoDelay = true;
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, KeepAliveTimeSeconds);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, KeepAliveIntervalSeconds);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, KeepAliveRetryCount);

            var stream = new NetworkStream(socket, true);
            NetworkStream? previous;
            lock (_stateLock)
            {
                previous = _stream;
                _stream = stream;
            }

            previous?.Dispose();
            LastError = string.Empty;
            _log.Info($"Connected to {socket.RemoteEndPoint}");

            new Thread(() => ReceiveLoop(stream)) { IsBackground = true, Name = $"{Name} receive" }.Start();
        }
        #endregion

        #region Send
        public bool Send(string text)
        {
            return Send(text, ReadOnlySpan<byte>.Empty);
        }

        public bool Send(string text, ReadOnlySpan<byte> data)
        {
            NetworkStream? stream = _stream;
            if (stream == null)
            {
                Fail("Send failed: not connected");
                return false;
            }

            int textLength = Encoding.UTF8.GetByteCount(text);
            if (textLength > MaxTextLength)
            {
                Fail($"Send failed: text is {textLength} bytes, limit {MaxTextLength}");
                return false;
            }

            byte[] header = new byte[HeaderLength + textLength];
            BinaryPrimitives.WriteInt32LittleEndian(header, textLength);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), data.Length);
            Encoding.UTF8.GetBytes(text, header.AsSpan(HeaderLength));

            try
            {
                lock (_sendLock)
                {
                    stream.Write(header);
                    stream.Write(data);
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                Fail($"Send failed: {ex.Message}", ex);
                Drop(stream);
                return false;
            }
        }
        #endregion

        #region Private
        private void ReceiveLoop(NetworkStream stream)
        {
            byte[] header = new byte[HeaderLength];

            try
            {
                while (true)
                {
                    ReadExactly(stream, header);
                    int textLength = BinaryPrimitives.ReadInt32LittleEndian(header);
                    int dataLength = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
                    if (textLength < 0 || textLength > MaxTextLength || dataLength < 0 || dataLength > MaxDataLength)
                    {
                        throw new InvalidDataException($"Invalid frame: text {textLength} bytes, data {dataLength} bytes");
                    }

                    byte[] text = new byte[textLength];
                    byte[] data = new byte[dataLength];
                    ReadExactly(stream, text);
                    ReadExactly(stream, data);

                    Raise(new TCPLinkMessage(Encoding.UTF8.GetString(text), data));
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidDataException)
            {
                Drop(stream, $"Connection closed: {ex.Message}", ex);
            }
        }

        private void Raise(TCPLinkMessage message)
        {
            try
            {
                MessageReceived?.Invoke(this, message);
            }
            catch (Exception ex)
            {
                _log.Error("MessageReceived handler failed", ex);
            }
        }

        private static void ReadExactly(Stream stream, Span<byte> buffer)
        {
            while (buffer.Length > 0)
            {
                int count = stream.Read(buffer);
                if (count == 0) throw new EndOfStreamException("Remote side closed the connection");

                buffer = buffer[count..];
            }
        }

        private void Drop(NetworkStream stream, string? error = null, Exception? ex = null)
        {
            lock (_stateLock)
            {
                if (_stream == stream)
                {
                    if (error != null) Fail(error, ex);
                    _stream = null;
                }
            }

            stream.Dispose();
        }

        protected void Fail(string message, Exception? ex = null)
        {
            LastError = message;
            _log.Error(message, ex);
        }

        public void Dispose()
        {
            Disconnect();
            GC.SuppressFinalize(this);
        }
        #endregion
    }
}
