using EQX.Core.Communication.Modbus;
using log4net;
using NModbus;
using NModbus.Serial;
using System.IO.Ports;

namespace EQX.Device.Jetting
{

    public class PJS100ModbusRTU : ModbusCommunicationBase
    {
        public override bool IsConnected
        {
            get
            {
                if (_serialPort == null) return false;
                return _serialPort.IsOpen;
            }
        }

        public PJS100ModbusRTU(string comPort, int baudRate = 115200, Parity parity = Parity.None, int dataBits = 8, StopBits stopBits = StopBits.One)
        {
            _comPort = comPort;
            _baudRate = baudRate;
            _parity = parity;
            _dataBits = dataBits;
            _stopBits = stopBits;
        }

        protected override string BusName => _comPort;

        public override bool Connect()
        {
            lock (SyncRoot)
            {
                ResetSlaveStates();
                try
                {
                    if (_serialPort == null)
                    {
                        _serialPort = new SerialPort(_comPort, _baudRate, _parity, _dataBits, _stopBits);
                        _serialPort.ReadTimeout = 1000;
                        _serialPort.WriteTimeout = 1000;
                    }

                    if (_serialPort.IsOpen)
                    {
                        _serialPort.Close();
                        Thread.Sleep(100);
                    }

                    _serialPort.Open();

                    ModbusMaster = new ModbusFactory().CreateRtuMaster(_serialPort);
                    ModbusMaster.Transport.WriteTimeout = 1000;
                    ModbusMaster.Transport.ReadTimeout = 1000;
                    ModbusMaster.Transport.Retries = 3;

                    _lastOpenError = null;
                    return true;
                }
                catch (Exception ex)
                {
                    if (ex.Message != _lastOpenError)
                    {
                        _log.Warn($"Open {_comPort} failed: {ex.Message}");
                        _lastOpenError = ex.Message;
                    }

                    Disconnect();
                    return false;
                }
            }
        }

        public override bool Disconnect()
        {
            lock (SyncRoot)
            {
                try
                {
                    if (_serialPort == null) return true;

                    if (_serialPort.IsOpen)
                    {
                        _serialPort.Close();
                        Thread.Sleep(100);
                    }

                    _serialPort.Dispose();
                    _serialPort = null;
                    ModbusMaster = null;

                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Raw function 0x03 read that accepts the PJS-100 padded byte count.
        /// Call it inside <see cref="ModbusCommunicationBase.Execute{T}"/> so it does not overlap another request.
        /// </summary>
        public ushort[] ReadingRegisters(byte slaveAddress, ushort startAddress, ushort numberOfRegisters)
        {
            if (_serialPort == null || _serialPort.IsOpen == false)
                throw new InvalidOperationException("Serial port is not open.");

            byte[] request = new byte[8];
            request[0] = slaveAddress;
            request[1] = 0x03;
            request[2] = (byte)(startAddress >> 8);
            request[3] = (byte)startAddress;
            request[4] = (byte)(numberOfRegisters >> 8);
            request[5] = (byte)numberOfRegisters;
            ushort requestCrc = ModbusCrc(request, 6);
            request[6] = (byte)(requestCrc & 0xFF);
            request[7] = (byte)(requestCrc >> 8);

            _serialPort.DiscardInBuffer();
            _serialPort.Write(request, 0, request.Length);

            // Header: [addr][fc][byte dau tien cua byte-count]
            byte[] header = ReadExact(3);
            if (header[0] != slaveAddress)
                throw new IOException($"Unexpected slave address 0x{header[0]:X2}.");

            if ((header[1] & 0x80) != 0)
            {
                ReadExact(2); // don not CRC cua khung exception [addr][fc|0x80][code][crc]
                throw new IOException($"Modbus exception 0x{header[2]:X2} for function 0x03.");
            }

            int dataBytes = numberOfRegisters * 2;
            byte[] rest;
            if (header[2] == dataBytes)
            {
                //  [addr][0x03][byteCount][data...][crcLo][crcHi]
                rest = ReadExact(dataBytes + 2);
            }
            else if (header[2] == 0x00)
            {
                // PJS-100: [addr][0x03][0x00][byteCount][data...][crcLo][crcHi]
                rest = ReadExact(1 + dataBytes + 2);
                if (rest[0] != dataBytes)
                    throw new IOException($"Unexpected byte count {rest[0]}, expected {dataBytes}.");
            }
            else
            {
                throw new IOException($"Unexpected byte count {header[2]}, expected {dataBytes}.");
            }

            byte[] frame = new byte[header.Length + rest.Length];
            Array.Copy(header, 0, frame, 0, header.Length);
            Array.Copy(rest, 0, frame, header.Length, rest.Length);

            int crcIndex = frame.Length - 2;
            ushort expectedCrc = ModbusCrc(frame, crcIndex);
            ushort actualCrc = (ushort)(frame[crcIndex] | (frame[crcIndex + 1] << 8));
            if (expectedCrc != actualCrc)
                throw new IOException($"CRC mismatch: expected 0x{expectedCrc:X4}, got 0x{actualCrc:X4}.");

            int dataStart = crcIndex - dataBytes;
            ushort[] values = new ushort[numberOfRegisters];
            for (int i = 0; i < numberOfRegisters; i++)
            {
                values[i] = (ushort)((frame[dataStart + i * 2] << 8) | frame[dataStart + i * 2 + 1]);
            }
            return values;
        }

        private byte[] ReadExact(int count)
        {
            byte[] buffer = new byte[count];
            int read = 0;
            long deadline = Environment.TickCount64 + _serialPort.ReadTimeout;
            while (read < count)
            {
                if (_serialPort.BytesToRead > 0)
                {
                    read += _serialPort.Read(buffer, read, count - read);
                }
                else if (Environment.TickCount64 > deadline)
                {
                    throw new TimeoutException($"Timeout reading response: expected {count} bytes, got {read}.");
                }
                else
                {
                    Thread.Sleep(5);
                }
            }
            return buffer;
        }

        private static ushort ModbusCrc(byte[] data, int length)
        {
            ushort crc = 0xFFFF;
            for (int i = 0; i < length; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 1) != 0) crc = (ushort)((crc >> 1) ^ 0xA001);
                    else crc >>= 1;
                }
            }
            return crc;
        }

        #region Privates
        private readonly string _comPort;
        private readonly int _baudRate;
        private readonly Parity _parity;
        private readonly int _dataBits;
        private readonly StopBits _stopBits;

        private SerialPort _serialPort;
        private readonly ILog _log = LogManager.GetLogger(nameof(PJS100ModbusRTU));
        private string? _lastOpenError;
        #endregion
    }
}
