using WMX3ApiCLR;

namespace EQX.ThirdParty.WMX
{
    /// <summary>
    /// Wrapper 1:1 cho CoreMotionApi_CLRLib.dll.
    /// </summary>
    public sealed class CoreMotionApi : IDisposable
    {
        private WMX3ApiCLR.CoreMotion? _raw;
        private bool _disposed;

        /// <summary>
        /// Gets the native WMX3 CoreMotion object owned by this wrapper.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when the wrapper has already been disposed.
        /// </exception>
        public WMX3ApiCLR.CoreMotion Raw =>
            _raw ?? throw new ObjectDisposedException(nameof(CoreMotionApi));

        /// <summary>Gets the native axis-control module.</summary>
        public WMX3ApiCLR.AxisControl AxisControl => Raw.AxisControl;
        /// <summary>Gets the native configuration module.</summary>
        public WMX3ApiCLR.Config Config => Raw.Config;
        /// <summary>Gets the native homing module.</summary>
        public WMX3ApiCLR.Home Home => Raw.Home;
        /// <summary>Gets the native positioning and interpolation module.</summary>
        public WMX3ApiCLR.Motion Motion => Raw.Motion;
        /// <summary>Gets the native axis-synchronization module.</summary>
        public WMX3ApiCLR.Sync Sync => Raw.Sync;
        /// <summary>Gets the native velocity-control module.</summary>
        public WMX3ApiCLR.Velocity Velocity => Raw.Velocity;
        /// <summary>Gets the native torque-control module.</summary>
        public WMX3ApiCLR.Torque Torque => Raw.Torque;

        /// <summary>
        /// Creates a CoreMotion wrapper attached to a WMX3 API instance.
        /// </summary>
        /// <param name="wmxApi">
        /// WMX3 API instance to share. When null, the global WMX3 API instance is used.
        /// </param>
        public CoreMotionApi(WMX3Api? wmxApi = null)
        {
            _raw = new WMX3ApiCLR.CoreMotion(
                wmxApi?.InstanceRaw ?? WMX3Api.Raw);
        }

        /// <summary>
        /// Creates a CoreMotion wrapper attached to a native WMX3 API instance.
        /// </summary>
        /// <param name="rawApi">Native WMX3 API instance to share.</param>
        public CoreMotionApi(WMX3ApiCLR.WMX3Api rawApi)
        {
            _raw = new WMX3ApiCLR.CoreMotion(rawApi ?? WMX3Api.Raw);
        }

        /// <summary>
        /// Creates a wrapper around an existing native CoreMotion object.
        /// </summary>
        /// <param name="rawMotion">Native CoreMotion object to wrap.</param>
        public CoreMotionApi(WMX3ApiCLR.CoreMotion rawMotion)
        {
            _raw = rawMotion ?? throw new ArgumentNullException(nameof(rawMotion));
        }

        /// <summary>
        /// Releases the native CoreMotion object owned by this wrapper.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _raw?.Dispose();
            _raw = null;
            _disposed = true;
        }

        /// <summary>
        /// Reads the current status of the CoreMotion engine and all configured axes.
        /// </summary>
        /// <param name="status">Receives the CoreMotion and axis status data.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetStatus(ref CoreMotionStatus status)
        {
            return Raw.GetStatus(ref status);
        }

        /// <summary>
        /// Checks whether the native CoreMotion device handle is valid.
        /// </summary>
        /// <returns>True when the device handle is valid; otherwise false.</returns>
        public bool IsDeviceValid()
        {
            return Raw.IsDeviceValid();
        }

        /// <summary>
        /// Converts a CoreMotion error code to a readable message.
        /// </summary>
        /// <param name="errorCode">Error code returned by a CoreMotion API call.</param>
        /// <returns>Text describing the error code.</returns>
        public static string ErrorToString(int errorCode)
        {
            return WMX3ApiCLR.CoreMotion.ErrorToString(errorCode);
        }

        /// <summary>
        /// Gets the version of CoreMotionApi_CLRLib.
        /// </summary>
        /// <param name="major">Receives the major version number.</param>
        /// <param name="minor">Receives the minor version number.</param>
        /// <param name="revision">Receives the revision number.</param>
        /// <param name="fix">Receives the fix or build number.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public static int GetLibVersion(
            ref int major,
            ref int minor,
            ref int revision,
            ref int fix)
        {
            return WMX3ApiCLR.CoreMotion.GetLibVersion(
                ref major,
                ref minor,
                ref revision,
                ref fix);
        }

        /// <summary>
        /// Turns the servo amplifier on or off for one axis.
        /// </summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="servoOn">1 to turn the servo on; 0 to turn it off.</param>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetServoOn(
            int axis,
            int servoOn,
            uint waitTimeMilliseconds = uint.MaxValue)
        {
            return AxisControl.SetServoOn(axis, servoOn, waitTimeMilliseconds);
        }

        /// <summary>
        /// Turns the servo amplifiers on or off for multiple axes.
        /// </summary>
        /// <param name="axes">Axis selection describing the target axes.</param>
        /// <param name="servoOn">1 to turn the servos on; 0 to turn them off.</param>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetServoOn(
            AxisSelection axes,
            int servoOn,
            uint waitTimeMilliseconds = uint.MaxValue)
        {
            return AxisControl.SetServoOn(axes, servoOn, waitTimeMilliseconds);
        }

        /// <summary>Clears the amplifier alarm of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int ClearAmpAlarm(int axis)
        {
            return AxisControl.ClearAmpAlarm(axis);
        }

        /// <summary>Clears the controller alarm of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int ClearAxisAlarm(int axis)
        {
            return AxisControl.ClearAxisAlarm(axis);
        }

        /// <summary>Sets the command mode used by an axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="mode">Position, velocity, torque, or another supported command mode.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetAxisCommandMode(int axis, AxisCommandMode mode)
        {
            return AxisControl.SetAxisCommandMode(axis, mode);
        }

        public int SetGearRatio(int axis, double numerator, double denominator)
        {
            return Config.SetGearRatio(axis, numerator, denominator);
        }

        public int SetAxisPolarity(int axis, sbyte polarity)
        {
            return Config.SetAxisPolarity(axis, polarity);
        }

        /// <summary>Gets the command mode currently used by an axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="mode">Receives the current axis command mode.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetAxisCommandMode(int axis, ref AxisCommandMode mode)
        {
            return AxisControl.GetAxisCommandMode(axis, ref mode);
        }

        /// <summary>Gets the commanded position of an axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="position">Receives the command position in configured axis units.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetPosCommand(int axis, ref double position)
        {
            return AxisControl.GetPosCommand(axis, ref position);
        }

        /// <summary>Gets the feedback position of an axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="position">Receives the feedback position in configured axis units.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetPosFeedback(int axis, ref double position)
        {
            return AxisControl.GetPosFeedback(axis, ref position);
        }

        /// <summary>Gets the commanded velocity of an axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="velocity">Receives the command velocity in configured axis units per second.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetVelCommand(int axis, ref double velocity)
        {
            return AxisControl.GetVelCommand(axis, ref velocity);
        }

        /// <summary>Gets the feedback velocity of an axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="velocity">Receives the feedback velocity in configured axis units per second.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetVelFeedback(int axis, ref double velocity)
        {
            return AxisControl.GetVelFeedback(axis, ref velocity);
        }

        /// <summary>Starts the configured homing sequence for one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 when the homing command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartHome(int axis)
        {
            return Home.StartHome(axis);
        }

        /// <summary>Starts the configured homing sequence for multiple axes.</summary>
        /// <param name="axes">Axis selection describing the axes to home.</param>
        /// <returns>0 when the homing command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartHome(AxisSelection axes)
        {
            return Home.StartHome(axes);
        }

        /// <summary>Cancels the active homing sequence of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int CancelHome(int axis)
        {
            return Home.Cancel(axis);
        }

        /// <summary>Sets or clears the HomeDone state of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="done">1 to set HomeDone; 0 to clear it.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetHomeDone(int axis, byte done)
        {
            return Home.SetHomeDone(axis, done);
        }

        /// <summary>Changes the command position without executing a move.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="position">New command position in configured axis units.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetCommandPos(int axis, double position)
        {
            return Home.SetCommandPos(axis, position);
        }

        /// <summary>Changes the feedback position value of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="position">New feedback position in configured axis units.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetFeedbackPos(int axis, double position)
        {
            return Home.SetFeedbackPos(axis, position);
        }

        /// <summary>Starts a relative single-axis position move.</summary>
        /// <param name="command">
        /// Move definition containing the axis, relative target distance, profile,
        /// velocity, acceleration, and deceleration.
        /// </param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartMov(WMX3ApiCLR.Motion.PosCommand command)
        {
            return Motion.StartMov(command);
        }

        /// <summary>Starts a triggered relative single-axis position move.</summary>
        /// <param name="command">Triggered move definition and its trigger condition.</param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartMov(WMX3ApiCLR.Motion.TriggerPosCommand command)
        {
            return Motion.StartMov(command);
        }

        /// <summary>Starts an absolute single-axis position move.</summary>
        /// <param name="command">
        /// Move definition containing the axis, absolute target position, profile,
        /// velocity, acceleration, and deceleration.
        /// </param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartPos(WMX3ApiCLR.Motion.PosCommand command)
        {
            return Motion.StartPos(command);
        }

        /// <summary>Starts continuous jog motion.</summary>
        /// <param name="command">
        /// Jog definition containing the axis, direction, velocity, acceleration,
        /// deceleration, and profile.
        /// </param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartJog(WMX3ApiCLR.Motion.JogCommand command)
        {
            return Motion.StartJog(command);
        }

        /// <summary>Starts an absolute multi-axis linear interpolation move.</summary>
        /// <param name="command">Linear interpolation axes, targets, and motion profile.</param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartLinearIntplPos(
            WMX3ApiCLR.Motion.LinearIntplCommand command)
        {
            return Motion.StartLinearIntplPos(command);
        }

        /// <summary>
        /// Starts a circular interpolation move defined by a center point and arc length.
        /// </summary>
        /// <param name="command">Circular path geometry, selected axes, and motion profile.</param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartCircularIntplPos(
            WMX3ApiCLR.Motion.CenterAndLengthCircularIntplCommand command)
        {
            return Motion.StartCircularIntplPos(command);
        }

        /// <summary>
        /// Starts a circular interpolation move defined by a center point and end point.
        /// </summary>
        /// <param name="command">Circular path geometry, selected axes, and motion profile.</param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartCircularIntplPos(
            WMX3ApiCLR.Motion.CenterAndEndCircularIntplCommand command)
        {
            return Motion.StartCircularIntplPos(command);
        }

        /// <summary>Starts a helical interpolation move.</summary>
        /// <param name="command">Helical path geometry, selected axes, and motion profile.</param>
        /// <returns>0 when the command is accepted; otherwise a CoreMotion error code.</returns>
        public int StartHelicalIntplPos(
            WMX3ApiCLR.Motion.HelicalIntplCommand command)
        {
            return Motion.StartHelicalIntplPos(command);
        }

        /// <summary>Stops one axis using its configured deceleration.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 when the stop command is accepted; otherwise a CoreMotion error code.</returns>
        public int Stop(int axis)
        {
            return Motion.Stop(axis);
        }

        /// <summary>Stops one axis using the specified deceleration.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="deceleration">Stop deceleration in configured axis units per second squared.</param>
        /// <returns>0 when the stop command is accepted; otherwise a CoreMotion error code.</returns>
        public int Stop(int axis, double deceleration)
        {
            return Motion.Stop(axis, deceleration);
        }

        /// <summary>Stops multiple selected axes.</summary>
        /// <param name="axes">Axis selection describing the axes to stop.</param>
        /// <returns>0 when the stop command is accepted; otherwise a CoreMotion error code.</returns>
        public int Stop(AxisSelection axes)
        {
            return Motion.Stop(axes);
        }

        /// <summary>Executes an immediate quick stop on one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 when the quick-stop command is accepted; otherwise a CoreMotion error code.</returns>
        public int ExecQuickStop(int axis)
        {
            return Motion.ExecQuickStop(axis);
        }

        /// <summary>Executes an immediate quick stop on multiple selected axes.</summary>
        /// <param name="axes">Axis selection describing the axes to stop.</param>
        /// <returns>0 when the quick-stop command is accepted; otherwise a CoreMotion error code.</returns>
        public int ExecQuickStop(AxisSelection axes)
        {
            return Motion.ExecQuickStop(axes);
        }

        /// <summary>Stops one axis within the requested deceleration time.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="timeMilliseconds">Requested stop time in milliseconds.</param>
        /// <returns>0 when the stop command is accepted; otherwise a CoreMotion error code.</returns>
        public int ExecTimedStop(int axis, double timeMilliseconds)
        {
            return Motion.ExecTimedStop(axis, timeMilliseconds);
        }

        /// <summary>Waits until motion on one axis finishes or the timeout expires.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="timeoutMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 when motion finishes; otherwise a timeout or CoreMotion error code.</returns>
        public int Wait(int axis, uint timeoutMilliseconds = uint.MaxValue)
        {
            return Motion.Wait(axis, timeoutMilliseconds);
        }

        /// <summary>Waits until motion on all selected axes finishes or the timeout expires.</summary>
        /// <param name="axes">Axis selection describing the axes to wait for.</param>
        /// <param name="timeoutMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 when all motion finishes; otherwise a timeout or CoreMotion error code.</returns>
        public int Wait(
            AxisSelection axes,
            uint timeoutMilliseconds = uint.MaxValue)
        {
            return Motion.Wait(axes, timeoutMilliseconds);
        }

        /// <summary>Pauses the active motion command on one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int Pause(int axis)
        {
            return Motion.Pause(axis);
        }

        /// <summary>Resumes a paused motion command on one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int Resume(int axis)
        {
            return Motion.Resume(axis);
        }

        /// <summary>Reads the homing parameters configured for one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="parameter">Receives the homing parameter structure.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetHomeParam(int axis, ref Config.HomeParam parameter)
        {
            return Config.GetHomeParam(axis, ref parameter);
        }

        /// <summary>Applies homing parameters to one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="parameter">Homing parameter structure to apply.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetHomeParam(int axis, Config.HomeParam parameter)
        {
            return Config.SetHomeParam(axis, parameter);
        }

        public int GetLimitParam(int axis, ref Config.LimitParam parameter)
        {
            return Config.GetLimitParam(axis, ref parameter);
        }

        public int SetLimitParam(int axis, Config.LimitParam parameter)
        {
            return Config.SetLimitParam(axis, parameter);
        }

        /// <summary>Reads the general configuration parameters of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="parameter">Receives the axis parameter structure.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetAxisParam(int axis, ref Config.AxisParam parameter)
        {
            return Config.GetAxisParam(axis, ref parameter);
        }

        /// <summary>Applies general configuration parameters to one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="parameter">Axis parameter structure to apply.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetAxisParam(int axis, Config.AxisParam parameter)
        {
            return Config.SetAxisParam(axis, parameter);
        }

        /// <summary>Reads the motion limits and profile parameters of one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="parameter">Receives the motion parameter structure.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetMotionParam(int axis, ref Config.MotionParam parameter)
        {
            return Config.GetMotionParam(axis, ref parameter);
        }

        /// <summary>Applies motion limits and profile parameters to one axis.</summary>
        /// <param name="axis">Zero-based WMX axis number.</param>
        /// <param name="parameter">Motion parameter structure to apply.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetMotionParam(int axis, Config.MotionParam parameter)
        {
            return Config.SetMotionParam(axis, parameter);
        }

        /// <summary>Imports and applies all CoreMotion configuration from a file.</summary>
        /// <param name="filePath">Absolute or relative path to the WMX configuration file.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int ImportAndSetAll(string filePath)
        {
            return Config.ImportAndSetAll(filePath);
        }

        /// <summary>Reads all CoreMotion configuration and exports it to a file.</summary>
        /// <param name="filePath">Destination path for the exported configuration file.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetAndExportAll(string filePath)
        {
            return Config.GetAndExportAll(filePath);
        }

        /// <summary>Creates a master-slave synchronization relationship.</summary>
        /// <param name="masterAxis">Zero-based axis number used as the synchronization master.</param>
        /// <param name="slaveAxis">Zero-based axis number that follows the master.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetSyncMasterSlave(int masterAxis, int slaveAxis)
        {
            return Sync.SetSyncMasterSlave(masterAxis, slaveAxis);
        }

        /// <summary>Creates a master-slave synchronization relationship with options.</summary>
        /// <param name="masterAxis">Zero-based axis number used as the synchronization master.</param>
        /// <param name="slaveAxis">Zero-based axis number that follows the master.</param>
        /// <param name="options">Synchronization ratio, direction, offset, and related options.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetSyncMasterSlave(
            int masterAxis,
            int slaveAxis,
            Sync.SyncOptions options)
        {
            return Sync.SetSyncMasterSlave(masterAxis, slaveAxis, options);
        }

        /// <summary>Removes the synchronization relationship from a slave axis.</summary>
        /// <param name="slaveAxis">Zero-based slave axis number to detach.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int ResolveSync(int slaveAxis)
        {
            return Sync.ResolveSync(slaveAxis);
        }

        /// <summary>Configures one multi-axis synchronization group.</summary>
        /// <param name="groupId">WMX synchronization-group identifier.</param>
        /// <param name="syncGroup">Group definition containing the synchronized axes and settings.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int SetSyncGroup(int groupId, Sync.SyncGroup syncGroup)
        {
            return Sync.SetSyncGroup(groupId, syncGroup);
        }

        /// <summary>Enables or disables a configured synchronization group.</summary>
        /// <param name="groupId">WMX synchronization-group identifier.</param>
        /// <param name="enable">1 to enable the group; 0 to disable it.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int EnableSyncGroup(int groupId, byte enable)
        {
            return Sync.EnableSyncGroup(groupId, enable);
        }

        /// <summary>Reads the current status of a synchronization group.</summary>
        /// <param name="groupId">WMX synchronization-group identifier.</param>
        /// <param name="status">Receives the current synchronization-group status.</param>
        /// <returns>0 on success; otherwise a CoreMotion error code.</returns>
        public int GetSyncGroupStatus(
            int groupId,
            ref Sync.SyncGroupStatus status)
        {
            return Sync.GetSyncGroupStatus(groupId, ref status);
        }
    }
}
