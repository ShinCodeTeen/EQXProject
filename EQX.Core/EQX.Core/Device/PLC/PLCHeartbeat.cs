namespace EQX.Core.Device.PLC
{
    public class PLCHeartbeat : IDisposable
    {
        private readonly IPLC _plc;
        private readonly string _sendDevice;
        private readonly string _receiveDevice;
        private readonly int _periodMs;
        private readonly int _timeoutMs;
        private readonly Timer _timer;
        private readonly object _tickLock = new object();
        private readonly short[] _received = new short[1];
        private short _counter;
        private short? _lastReceived;
        private long? _lastChangeTick;

        public PLCHeartbeat(IPLC plc, string sendDevice, string receiveDevice, int periodMs = 500, int timeoutMs = 3000)
        {
            _plc = plc;
            _sendDevice = sendDevice;
            _receiveDevice = receiveDevice;
            _periodMs = periodMs;
            _timeoutMs = timeoutMs;
            _timer = new Timer(_ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
        }

        public bool IsAlive { get; private set; }

        public void Start()
        {
            lock (_tickLock)
            {
                _lastReceived = null;
                _lastChangeTick = null;
            }
            _timer.Change(0, _periodMs);
        }

        public void Stop()
        {
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            lock (_tickLock) IsAlive = false;
        }

        private void Tick()
        {
            if (Monitor.TryEnter(_tickLock) == false) return;

            try
            {
                _plc.WriteWords(_sendDevice, new[] { ++_counter });

                if (_plc.ReadWords(_receiveDevice, _received))
                {
                    if (_lastReceived != null && _received[0] != _lastReceived) _lastChangeTick = Environment.TickCount64;
                    _lastReceived = _received[0];
                }

                IsAlive = _lastChangeTick is long tick && Environment.TickCount64 - tick < _timeoutMs;
            }
            finally
            {
                Monitor.Exit(_tickLock);
            }
        }

        public void Dispose()
        {
            _timer.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
