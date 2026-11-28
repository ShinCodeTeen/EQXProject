using EQX.Core.Common;
using NModbus;

namespace EQX.Core.Communication.Modbus
{
    public interface IModbusCommunication : IHandleConnection
    {
        IModbusMaster ModbusMaster { get; }

        /// <summary>
        /// Runs one request for <paramref name="slaveId"/> with the bus to itself.
        /// Throws <see cref="ModbusSlaveOfflineException"/> without touching the bus while that slave is offline.
        /// The default bodies only keep other implementations compiling: they give no bus lock and no offline skip.
        /// </summary>
        T Execute<T>(byte slaveId, Func<IModbusMaster, T> request) => request(ModbusMaster);

        void Execute(byte slaveId, Action<IModbusMaster> request) => request(ModbusMaster);

        /// <summary>
        /// True while the bus is connected and <paramref name="slaveId"/> is answering.
        /// Unlike <see cref="IHandleConnection.IsConnected"/> (port open), this turns false when the device stops answering.
        /// The default body only knows the port state.
        /// </summary>
        bool IsSlaveOnline(byte slaveId) => IsConnected;
    }
}
