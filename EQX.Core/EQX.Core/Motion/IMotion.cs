using EQX.Core.Common;

namespace EQX.Core.Motion
{
    public interface IMotion : IHandleConnection, IIdentifier
    {
        /// <summary>
        /// Lock moving to abs position that not match interlock condition
        /// <br/> Example, target position is larger than required position
        /// <br/> or target position is smaller than required position
        /// <br/>
        /// <br/> Target position in <see cref="MotioBase.MoveAbs(double position)"/> should be passing to this interlock checking Func<double, bool>()
        /// </summary>
        Dictionary<string, Func<double, bool>>? PositionAbsMoveInterlocks { get; set; }
        Dictionary<string, Func<bool>>? PositionIncreaseInterlocks { get; set; }
        Dictionary<string, Func<bool>>? PositionDecreaseInterlocks { get; set; }
        Dictionary<string, Func<bool>>? OriginInterlocks { get; set; }

        IMotionStatus Status { get; }
        IMotionParameter Parameter { get; }

        bool Initialization();

        bool MotionOn();
        bool MotionOff();

        bool SearchOrigin();

        bool MoveInc(double position);
        /// <summary>
        /// Move increase position
        /// </summary>
        /// <param name="position">Unit: mm</param>
        /// <param name="speed">Unit: mm/s</param>
        /// <returns></returns>
        bool MoveInc(double position, double speed);
        bool MoveAbs(double position);
        /// <summary>
        /// Move absolute position
        /// </summary>
        /// <param name="position">Unit: mm</param>
        /// <param name="speed">Unit: mm/s</param>
        /// <returns></returns>
        bool MoveAbs(double position, double speed);

        void MoveJog(double speed, bool isForward);

        bool Stop(bool forceStop = false);

        bool AlarmReset();
        /// <summary>
        /// Is Axis On Position
        /// </summary>
        /// <param name="dPosition">Unit: mm</param>
        /// <returns></returns>
        bool IsOnPosition(double dPosition);

        bool ClearPosition();
    }
}
