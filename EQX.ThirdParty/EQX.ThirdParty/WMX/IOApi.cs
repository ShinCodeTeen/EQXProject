using WMX3ApiCLR;

namespace EQX.ThirdParty.WMX
{
    /// <summary>
    /// Wrapper 1:1 cho IOApi_CLRLib.dll.
    /// </summary>
    public sealed class IOApi : IDisposable
    {
        private WMX3ApiCLR.Io? _raw;
        private bool _disposed;

        /// <summary>
        /// Gets the native WMX3 I/O object owned by this wrapper.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when the wrapper has already been disposed.
        /// </exception>
        public WMX3ApiCLR.Io Raw =>
            _raw ?? throw new ObjectDisposedException(nameof(IOApi));

        /// <summary>
        /// Creates an I/O wrapper attached to a WMX3 API instance.
        /// </summary>
        /// <param name="wmxApi">
        /// WMX3 API instance to share. When null, the global WMX3 API instance is used.
        /// </param>
        public IOApi(WMX3Api? wmxApi = null)
        {
            _raw = new WMX3ApiCLR.Io(wmxApi?.InstanceRaw ?? WMX3Api.Raw);
        }

        /// <summary>
        /// Creates an I/O wrapper attached to a native WMX3 API instance.
        /// </summary>
        /// <param name="rawApi">Native WMX3 API instance to share.</param>
        public IOApi(WMX3ApiCLR.WMX3Api rawApi)
        {
            _raw = new WMX3ApiCLR.Io(rawApi ?? WMX3Api.Raw);
        }

        /// <summary>
        /// Creates a wrapper around an existing native WMX3 I/O object.
        /// </summary>
        /// <param name="rawIo">Native I/O object to wrap.</param>
        public IOApi(WMX3ApiCLR.Io rawIo)
        {
            _raw = rawIo ?? throw new ArgumentNullException(nameof(rawIo));
        }

        /// <summary>
        /// Releases the native I/O object owned by this wrapper.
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
        /// Reads one digital input bit.
        /// </summary>
        /// <param name="byteOffset">Input process-image byte offset.</param>
        /// <param name="bitOffset">Bit position within the byte, normally 0 through 7.</param>
        /// <param name="bitData">Receives 0 for OFF or 1 for ON.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int GetInBit(int byteOffset, int bitOffset, ref byte bitData)
        {
            return Raw.GetInBit(byteOffset, bitOffset, ref bitData);
        }

        /// <summary>
        /// Reads one byte from the digital input process image.
        /// </summary>
        /// <param name="byteOffset">Input process-image byte offset.</param>
        /// <param name="byteData">Receives the input byte value.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int GetInByte(int byteOffset, ref byte byteData)
        {
            return Raw.GetInByte(byteOffset, ref byteData);
        }

        /// <summary>
        /// Reads a consecutive range of bytes from the digital input process image.
        /// </summary>
        /// <param name="byteOffset">Starting input byte offset.</param>
        /// <param name="size">Number of bytes to read.</param>
        /// <param name="inData">Receives the input data buffer.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int GetInBytes(int byteOffset, int size, ref byte[] inData)
        {
            return Raw.GetInBytes(byteOffset, size, ref inData);
        }

        /// <summary>
        /// Writes one digital output bit.
        /// </summary>
        /// <param name="byteOffset">Output process-image byte offset.</param>
        /// <param name="bitOffset">Bit position within the byte, normally 0 through 7.</param>
        /// <param name="bitData">Output value: 0 for OFF or 1 for ON.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int SetOutBit(int byteOffset, int bitOffset, byte bitData)
        {
            return Raw.SetOutBit(byteOffset, bitOffset, bitData);
        }

        /// <summary>
        /// Reads back one digital output bit.
        /// </summary>
        /// <param name="byteOffset">Output process-image byte offset.</param>
        /// <param name="bitOffset">Bit position within the byte, normally 0 through 7.</param>
        /// <param name="bitData">Receives 0 for OFF or 1 for ON.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int GetOutBit(int byteOffset, int bitOffset, ref byte bitData)
        {
            return Raw.GetOutBit(byteOffset, bitOffset, ref bitData);
        }

        /// <summary>
        /// Writes one byte to the digital output process image.
        /// </summary>
        /// <param name="byteOffset">Output process-image byte offset.</param>
        /// <param name="byteData">Byte value to write.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int SetOutByte(int byteOffset, byte byteData)
        {
            return Raw.SetOutByte(byteOffset, byteData);
        }

        /// <summary>
        /// Reads back one byte from the digital output process image.
        /// </summary>
        /// <param name="byteOffset">Output process-image byte offset.</param>
        /// <param name="byteData">Receives the output byte value.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int GetOutByte(int byteOffset, ref byte byteData)
        {
            return Raw.GetOutByte(byteOffset, ref byteData);
        }

        /// <summary>
        /// Writes a consecutive range of bytes to the digital output process image.
        /// </summary>
        /// <param name="byteOffset">Starting output byte offset.</param>
        /// <param name="size">Number of bytes to write.</param>
        /// <param name="outData">Buffer containing the output values.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int SetOutBytes(int byteOffset, int size, byte[] outData)
        {
            return Raw.SetOutBytes(byteOffset, size, outData);
        }

        /// <summary>
        /// Reads back a consecutive range of digital output bytes.
        /// </summary>
        /// <param name="byteOffset">Starting output byte offset.</param>
        /// <param name="size">Number of bytes to read.</param>
        /// <param name="outData">Receives the output data buffer.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int GetOutBytes(int byteOffset, int size, ref byte[] outData)
        {
            return Raw.GetOutBytes(byteOffset, size, ref outData);
        }

        /// <summary>
        /// Writes multiple output bits in a single API call.
        /// </summary>
        /// <param name="byteOffsets">Byte offset for each output bit.</param>
        /// <param name="bitOffsets">Bit position for each output bit.</param>
        /// <param name="bitData">Output value for each bit: 0 for OFF or 1 for ON.</param>
        /// <param name="count">Number of entries to use from the three arrays.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public int SetOutBits(
            int[] byteOffsets,
            int[] bitOffsets,
            byte[] bitData,
            int count)
        {
            return Raw.SetOutBits(byteOffsets, bitOffsets, bitData, count);
        }

        /// <summary>
        /// Checks whether the native WMX3 I/O device handle is valid.
        /// </summary>
        /// <returns>True when the I/O device handle is valid; otherwise false.</returns>
        /// <summary>
        /// Reads analog input data as short (16-bit).
        /// </summary>
        public int GetInAnalogDataShort(int byteOffset, ref short analogData)
        {
            return Raw.GetInAnalogDataShort(byteOffset, ref analogData);
        }

        /// <summary>
        /// Reads analog input data as int (32-bit).
        /// </summary>
        public int GetInAnalogDataInt(int byteOffset, ref int analogData)
        {
            return Raw.GetInAnalogDataInt(byteOffset, ref analogData);
        }

        /// <summary>
        /// Reads back analog output data as short (16-bit).
        /// </summary>
        public int GetOutAnalogDataShort(int byteOffset, ref short analogData)
        {
            return Raw.GetOutAnalogDataShort(byteOffset, ref analogData);
        }

        /// <summary>
        /// Reads back analog output data as int (32-bit).
        /// </summary>
        public int GetOutAnalogDataInt(int byteOffset, ref int analogData)
        {
            return Raw.GetOutAnalogDataInt(byteOffset, ref analogData);
        }

        /// <summary>
        /// Writes analog output data as short (16-bit).
        /// </summary>
        public int SetOutAnalogDataShort(int byteOffset, short analogData)
        {
            return Raw.SetOutAnalogDataShort(byteOffset, analogData);
        }

        /// <summary>
        /// Writes analog output data as int (32-bit).
        /// </summary>
        public int SetOutAnalogDataInt(int byteOffset, int analogData)
        {
            return Raw.SetOutAnalogDataInt(byteOffset, analogData);
        }

        public bool IsDeviceValid()
        {
            return Raw.IsDeviceValid();
        }

        /// <summary>
        /// Converts a WMX3 I/O error code to a readable message.
        /// </summary>
        /// <param name="errorCode">Error code returned by an I/O API call.</param>
        /// <returns>Text describing the error code.</returns>
        public static string ErrorToString(int errorCode)
        {
            return WMX3ApiCLR.Io.ErrorToString(errorCode);
        }

        /// <summary>
        /// Gets the version of IOApi_CLRLib.
        /// </summary>
        /// <param name="major">Receives the major version number.</param>
        /// <param name="minor">Receives the minor version number.</param>
        /// <param name="revision">Receives the revision number.</param>
        /// <param name="fix">Receives the fix or build number.</param>
        /// <returns>0 on success; otherwise a WMX3 I/O error code.</returns>
        public static int GetLibVersion(
            ref int major,
            ref int minor,
            ref int revision,
            ref int fix)
        {
            return WMX3ApiCLR.Io.GetLibVersion(
                ref major,
                ref minor,
                ref revision,
                ref fix);
        }
    }
}
