using WMX3ApiCLR;

namespace EQX.ThirdParty.WMX
{
    /// <summary>
    /// Wrapper 1:1 cho WMX3Api_CLRLib.dll.
    /// Không chứa polling, retry hoặc logic vận hành máy.
    /// </summary>
    public sealed class WMX3Api : IDisposable
    {
        private WMX3ApiCLR.WMX3Api? _raw;
        private bool _disposed;
        private static WMX3ApiCLR.WMX3Api? _globalRaw;
        private static readonly object GlobalLock = new object();

        /// <summary>
        /// Gets the lazily created global WMX3 API instance used by wrappers that
        /// are constructed without an explicit <see cref="WMX3Api"/> instance.
        /// </summary>
        public static WMX3ApiCLR.WMX3Api Raw
        {
            get
            {
                if (_globalRaw == null)
                {
                    lock (GlobalLock)
                    {
                        _globalRaw ??= new WMX3ApiCLR.WMX3Api();
                    }
                }

                return _globalRaw;
            }
        }

        /// <summary>
        /// Gets the native WMX3 API instance owned by this wrapper.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when the wrapper has already been disposed.
        /// </exception>
        public WMX3ApiCLR.WMX3Api InstanceRaw =>
            _raw ?? throw new ObjectDisposedException(nameof(WMX3Api));

        /// <summary>
        /// Creates a wrapper and a new native WMX3 API instance.
        /// </summary>
        public WMX3Api()
        {
            _raw = new WMX3ApiCLR.WMX3Api();
        }

        /// <summary>
        /// Creates a wrapper around an existing native WMX3 API instance.
        /// </summary>
        /// <param name="rawApi">Native WMX3 API instance to wrap.</param>
        public WMX3Api(WMX3ApiCLR.WMX3Api rawApi)
        {
            _raw = rawApi ?? throw new ArgumentNullException(nameof(rawApi));
        }

        /// <summary>
        /// Releases the native WMX3 API instance owned by this wrapper.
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
        /// Creates a WMX3 device and attaches it to the real-time engine.
        /// </summary>
        /// <param name="path">WMX3 runtime installation directory.</param>
        /// <param name="type">Type of WMX3 device to create.</param>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <param name="core">CPU core used by the engine; -1 lets WMX3 select it automatically.</param>
        /// <param name="affinityMask">CPU affinity mask; 0 uses the WMX3 default.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int CreateDevice(
            string path,
            DeviceType type = DeviceType.DeviceTypeNormal,
            uint waitTimeMilliseconds = uint.MaxValue,
            int core = -1,
            ulong affinityMask = 0)
        {
            return InstanceRaw.CreateDevice(
                path,
                type,
                waitTimeMilliseconds,
                core,
                affinityMask);
        }

        /// <summary>
        /// Closes the active WMX3 device.
        /// </summary>
        /// <param name="exitNoDev">
        /// True to allow the engine to exit when no device remains; otherwise false.
        /// </param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int CloseDevice(bool exitNoDev = true)
        {
            return InstanceRaw.CloseDevice(exitNoDev);
        }

        /// <summary>
        /// Checks whether the current native WMX3 device handle is valid.
        /// </summary>
        /// <returns>True when the device handle is valid; otherwise false.</returns>
        public bool IsDeviceValid()
        {
            return InstanceRaw.IsDeviceValid();
        }

        /// <summary>
        /// Gets the identifier assigned to the current WMX3 device.
        /// </summary>
        /// <param name="id">Receives the device identifier.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int GetDeviceID(ref int id)
        {
            return InstanceRaw.GetDeviceID(ref id);
        }

        /// <summary>
        /// Sets the user-visible name of the current WMX3 device.
        /// </summary>
        /// <param name="name">Device name to assign.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int SetDeviceName(string name)
        {
            return InstanceRaw.SetDeviceName(name);
        }

        /// <summary>
        /// Gets the user-visible name of the current WMX3 device.
        /// </summary>
        /// <param name="name">Receives the current device name.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int GetDeviceName(ref string name)
        {
            return InstanceRaw.GetDeviceName(ref name);
        }

        /// <summary>
        /// Gets information about all devices attached to the WMX3 engine.
        /// </summary>
        /// <param name="devices">Receives the device collection and its status information.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int GetAllDevices(ref DevicesInfo devices)
        {
            return InstanceRaw.GetAllDevices(ref devices);
        }

        /// <summary>
        /// Starts real-time fieldbus communication.
        /// </summary>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int StartCommunication(uint waitTimeMilliseconds = uint.MaxValue)
        {
            return InstanceRaw.StartCommunication(waitTimeMilliseconds);
        }

        /// <summary>
        /// Stops real-time fieldbus communication.
        /// </summary>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int StopCommunication(uint waitTimeMilliseconds = uint.MaxValue)
        {
            return InstanceRaw.StopCommunication(waitTimeMilliseconds);
        }

        /// <summary>
        /// Reads the current WMX3 engine state and engine error information.
        /// </summary>
        /// <param name="status">Receives the current engine status.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int GetEngineStatus(ref EngineStatus status)
        {
            return InstanceRaw.GetEngineStatus(ref status);
        }

        /// <summary>
        /// Starts the WMX3 real-time engine process.
        /// </summary>
        /// <param name="path">WMX3 runtime installation directory.</param>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <param name="core">CPU core used by the engine; -1 lets WMX3 select it automatically.</param>
        /// <param name="affinityMask">CPU affinity mask; 0 uses the WMX3 default.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int StartEngine(
            string path,
            uint waitTimeMilliseconds = uint.MaxValue,
            int core = -1,
            ulong affinityMask = 0)
        {
            return InstanceRaw.StartEngine(
                path,
                waitTimeMilliseconds,
                core,
                affinityMask);
        }

        /// <summary>
        /// Stops the WMX3 real-time engine process.
        /// </summary>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int StopEngine(uint waitTimeMilliseconds = uint.MaxValue)
        {
            return InstanceRaw.StopEngine(waitTimeMilliseconds);
        }

        /// <summary>
        /// Restarts the WMX3 real-time engine process.
        /// </summary>
        /// <param name="path">WMX3 runtime installation directory.</param>
        /// <param name="waitTimeMilliseconds">
        /// Maximum wait time in milliseconds. <see cref="uint.MaxValue"/> means infinite wait.
        /// </param>
        /// <param name="core">CPU core used by the engine; -1 lets WMX3 select it automatically.</param>
        /// <param name="affinityMask">CPU affinity mask; 0 uses the WMX3 default.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public int RestartEngine(
            string path,
            uint waitTimeMilliseconds = uint.MaxValue,
            int core = -1,
            ulong affinityMask = 0)
        {
            return InstanceRaw.RestartEngine(
                path,
                waitTimeMilliseconds,
                core,
                affinityMask);
        }

        /// <summary>
        /// Converts a WMX3 error code to a readable message.
        /// </summary>
        /// <param name="errorCode">WMX3 error code returned by an API call.</param>
        /// <returns>Text describing the error code.</returns>
        public static string ErrorToString(int errorCode)
        {
            return WMX3ApiCLR.WMX3Api.ErrorToString(errorCode);
        }

        /// <summary>
        /// Gets the version of WMX3Api_CLRLib.
        /// </summary>
        /// <param name="major">Receives the major version number.</param>
        /// <param name="minor">Receives the minor version number.</param>
        /// <param name="revision">Receives the revision number.</param>
        /// <param name="fix">Receives the fix or build number.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public static int GetLibVersion(
            ref int major,
            ref int minor,
            ref int revision,
            ref int fix)
        {
            return WMX3ApiCLR.WMX3Api.GetLibVersion(
                ref major,
                ref minor,
                ref revision,
                ref fix);
        }

        /// <summary>
        /// Gets the version of the native IMDll real-time driver.
        /// </summary>
        /// <param name="version">Receives the IMDll version number.</param>
        /// <param name="revision">Receives the IMDll revision number.</param>
        /// <returns>0 on success; otherwise a WMX3 error code.</returns>
        public static int GetIMDllVersion(ref int version, ref int revision)
        {
            return WMX3ApiCLR.WMX3Api.GetIMDllVersion(ref version, ref revision);
        }
    }
}
