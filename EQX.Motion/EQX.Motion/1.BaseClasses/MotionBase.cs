using EQX.Core.Interlock;
using EQX.Core.Motion;
using log4net;

namespace EQX.Motion
{
    public class MotionBase : IMotion
    {
        public Dictionary<string, Func<bool>>? PositionIncreaseInterlocks { get; set; }
        public Dictionary<string, Func<bool>>? PositionDecreaseInterlocks { get; set; }
        public Dictionary<string, Func<bool>>? OriginInterlocks { get; set; }
        public Dictionary<string, Func<double, bool>>? PositionAbsMoveInterlocks { get; set; }

        public IMotionStatus Status { get; protected set; }
        public IMotionParameter Parameter { get; protected set; }
        public int Id { get; init; }
        public string Name { get; init; }
        public virtual bool IsConnected { get; protected set; }

        public MotionBase(int id, string name, IMotionParameter parameter)
        {
            Id = id;
            Name = name;
            Parameter = parameter;

            Status = new MotionStatus();

            cts = new CancellationTokenSource();
            Task.Factory.StartNew(async () =>
            {
                while (true)
                {
                    // An exception here used to end the loop silently, the status then stopped updating for good
                    try
                    {
                        UpdateAxisStatus();
                        lastStatusError = null;
                    }
                    catch (Exception ex)
                    {
                        if (ex.Message != lastStatusError) LogManager.GetLogger("Motion").Error($"{Name} UpdateAxisStatus failed", ex);
                        lastStatusError = ex.Message;
                    }
                    await Task.Delay(50);
                }
            }, cts.Token);
        }

        private CancellationTokenSource cts;
        private string? lastStatusError;

        #region Virtual Methods
        protected virtual bool ActualConnect()
        {
            return true;
        }

        protected virtual bool ActualDisconnect()
        {
            return true;
        }

        protected virtual bool ActualSearchOrigin()
        {
            return true;
        }

        protected virtual bool ActualInitialization()
        {
            return true;
        }

        protected virtual bool ActualMotionOff()
        {
            return true;
        }

        protected virtual bool ActualMotionOn()
        {
            return true;
        }

        protected virtual bool ActualMoveAbs(double position, double speed)
        {
            return true;
        }

        protected virtual bool ActualMoveInc(double position, double speed)
        {
            return true;
        }

        protected virtual void ActualMoveJog(double speed, bool isForward) { }

        public virtual bool AlarmReset()
        {
            return true;
        }

        protected virtual void UpdateAxisStatus() { }
        #endregion
        public override string ToString() => Name;

        private void StatusUpdateTimer_Elapsed(object? sender, System.Timers.ElapsedEventArgs e)
        {
            if (IsConnected == false) return;

            //lock (searchOriginLock)
            {
                UpdateAxisStatus();
            }
        }

        public bool Connect()
        {
            return ActualConnect();
        }

        public bool Disconnect()
        {
            return ActualDisconnect();
        }

        public bool Initialization()
        {
            return ActualInitialization();
        }

        public bool MotionOff()
        {
            return ActualMotionOff();
        }

        public bool MotionOn()
        {
            return ActualMotionOn();
        }

        public bool MoveAbs(double position)
        {
            return MoveAbs(position, Parameter.Velocity);
        }

        public bool MoveAbs(double position, double speed)
        {
            if (position > Status.ActualPosition && PositionIncreaseInterlocks != null)
            {
                var blockedInterlock = PositionIncreaseInterlocks?.FirstOrDefault(i => !i.Value());

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, "Move INCREMENTAL", blockedInterlock?.Key!);
                    return false;
                }
            }

            if (position < Status.ActualPosition && PositionDecreaseInterlocks != null)
            {
                var blockedInterlock = PositionDecreaseInterlocks?.FirstOrDefault(i => !i.Value());

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, "Move DECREMENTAL", blockedInterlock?.Key!);
                    return false;
                }
            }

            if (PositionAbsMoveInterlocks != null)
            {
                var blockedInterlock = PositionAbsMoveInterlocks?.FirstOrDefault(i => !i.Value(position));

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, $"Move ABS to {position}mm", blockedInterlock?.Key!);
                    return false;
                }
            }

            return ActualMoveAbs(position, speed);
        }

        public bool MoveInc(double position)
        {
            return MoveInc(position, Parameter.Velocity);
        }

        public bool MoveInc(double position, double speed)
        {
            if (position > Status.ActualPosition && PositionIncreaseInterlocks != null)
            {
                var blockedInterlock = PositionIncreaseInterlocks?.FirstOrDefault(i => !i.Value());

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, "Move INCREMENTAL", blockedInterlock?.Key!);
                    return false;
                }
            }

            if (position < Status.ActualPosition && PositionDecreaseInterlocks != null)
            {
                var blockedInterlock = PositionDecreaseInterlocks?.FirstOrDefault(i => !i.Value());

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, "Move DECREMENTAL", blockedInterlock?.Key!);
                    return false;
                }
            }

            if (PositionAbsMoveInterlocks != null)
            {
                var blockedInterlock = PositionAbsMoveInterlocks?.FirstOrDefault(i => !i.Value(Status.ActualPosition + position));

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, $"Move INC to {Status.ActualPosition + position}mm", blockedInterlock?.Key!);
                    return false;
                }
            }

            return ActualMoveInc(position, speed);
        }

        public void MoveJog(double speed, bool isForward)
        {
            if (speed > 0 && PositionIncreaseInterlocks != null)
            {
                var blockedInterlock = PositionIncreaseInterlocks?.FirstOrDefault(i => !i.Value());

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, "Move INCREMENTAL", blockedInterlock?.Key!);
                    return;
                }
            }

            if (speed < 0 && PositionDecreaseInterlocks != null)
            {
                var blockedInterlock = PositionDecreaseInterlocks?.FirstOrDefault(i => !i.Value());

                if (blockedInterlock?.Key != null)
                {
                    InterlockMonitor.InterlockBlocked(this, "Move DECREMENTAL", blockedInterlock?.Key!);
                    return;
                }
            }

            ActualMoveJog(speed, isForward);
        }

        public bool SearchOrigin()
        {
            var blockedInterlock = OriginInterlocks?.FirstOrDefault(i => !i.Value());

            if (blockedInterlock?.Key != null)
            {
                InterlockMonitor.InterlockBlocked(this, "Search Origin", blockedInterlock?.Key!);
                return false;
            }
            // Lock to prevent IsHomeDone status Set / Clear by timer
            //lock (searchOriginLock)
            {
                ((MotionStatus)Status).IsHomeDone = false;

                return ActualSearchOrigin();
            }
        }

        public virtual bool Stop(bool forceStop = true)
        {
            return true;
        }

        protected double PulseToMM(int pulse)
        {
            return pulse * 1.0 * Parameter.Unit / Parameter.Pulse;
        }

        protected int MMtoPulse(double mm)
        {
            return (int)(mm * 1.0 * Parameter.Pulse / Parameter.Unit);
        }

        public virtual bool IsOnPosition(double dPosition)
        {
            return (Math.Abs(Status.ActualPosition - dPosition) < allowPositionDiff) & (Status.IsMotioning == false);
        }

        public virtual bool ClearPosition()
        {
            return true;
        }

        protected double allowPositionDiff = 0.02;
    }
}
