namespace EQX.Core.Communication.Modbus
{
    /// <summary>
    /// The slave stopped answering and is skipped until its next probe, so the request was not sent.
    /// Derives from <see cref="TimeoutException"/> because that is what sending it would have produced.
    /// </summary>
    public class ModbusSlaveOfflineException : TimeoutException
    {
        public ModbusSlaveOfflineException(string busName, byte slaveId)
            : base($"{busName} slave {slaveId} is offline.")
        {
            BusName = busName;
            SlaveId = slaveId;
        }

        public string BusName { get; }
        public byte SlaveId { get; }
    }
}
