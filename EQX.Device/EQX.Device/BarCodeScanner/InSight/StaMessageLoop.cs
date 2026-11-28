using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace EQX.Device.BarCodeScanner.InSight
{
    [SupportedOSPlatform("windows")]
    internal sealed class StaMessageLoop : IDisposable
    {
        private const uint Infinite = 0xFFFFFFFF;
        private const uint QsAllInput = 0x04FF;
        private const uint MwmoInputAvailable = 0x0004;
        private const uint PmRemove = 0x0001;

        private readonly ConcurrentQueue<Action> _queue = new ConcurrentQueue<Action>();
        private readonly AutoResetEvent _signal = new AutoResetEvent(false);
        private readonly Thread _thread;
        private volatile bool _stopping;

        public StaMessageLoop(string name)
        {
            using var ready = new ManualResetEventSlim();
            _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = name };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            ready.Wait();
        }

        public bool IsLoopThread => Thread.CurrentThread == _thread;

        public void Post(Action work)
        {
            _queue.Enqueue(work);
            _signal.Set();
        }

        public T Invoke<T>(Func<T> work, int timeoutMs = Timeout.Infinite)
        {
            if (IsLoopThread) return work();

            T result = default!;
            ExceptionDispatchInfo? error = null;
            var done = new ManualResetEventSlim();
            Post(() =>
            {
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    error = ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    done.Set();
                }
            });

            if (done.Wait(timeoutMs) == false) throw new TimeoutException($"No answer from the {_thread.Name} thread within {timeoutMs} ms");

            done.Dispose();
            error?.Throw();
            return result;
        }

        public void Dispose()
        {
            if (_stopping) return;

            _stopping = true;
            _signal.Set();
            if (IsLoopThread == false) _thread.Join(3000);
            _signal.Dispose();
        }

        private void Run(ManualResetEventSlim ready)
        {
            SynchronizationContext.SetSynchronizationContext(new LoopContext(this));
            IntPtr[] handles = { _signal.SafeWaitHandle.DangerousGetHandle() };
            ready.Set();

            while (_stopping == false)
            {
                MsgWaitForMultipleObjectsEx(1, handles, Infinite, QsAllInput, MwmoInputAvailable);

                while (_queue.TryDequeue(out Action? work))
                {
                    try
                    {
                        work();
                    }
                    catch (Exception)
                    {
                    }
                }

                while (PeekMessage(out Msg message, IntPtr.Zero, 0, 0, PmRemove))
                {
                    TranslateMessage(ref message);
                    DispatchMessage(ref message);
                }
            }
        }

        private sealed class LoopContext : SynchronizationContext
        {
            private readonly StaMessageLoop _loop;

            public LoopContext(StaMessageLoop loop)
            {
                _loop = loop;
            }

            public override void Post(SendOrPostCallback d, object? state) => _loop.Post(() => d(state));

            public override void Send(SendOrPostCallback d, object? state) => _loop.Invoke(() =>
            {
                d(state);
                return true;
            });

            public override SynchronizationContext CreateCopy() => this;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Msg
        {
            public IntPtr Hwnd;
            public uint Message;
            public IntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int PointX;
            public int PointY;
        }

        [DllImport("user32.dll")]
        private static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr[] handles, uint milliseconds, uint wakeMask, uint flags);

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out Msg message, IntPtr hwnd, uint filterMin, uint filterMax, uint removeMessage);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref Msg message);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref Msg message);
    }
}
