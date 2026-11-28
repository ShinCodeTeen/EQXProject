using EQX.Core.Device.BarCodeScanner;

namespace EQX.Device.BarCodeScanner
{
    /// <summary>
    /// What an SR-X300 offers on top of <see cref="IBarCodeScanner"/>, whatever the transport is:
    /// the trigger held on the IO of the machine, the OK / ERROR / BUSY lines coming back from the
    /// OUT terminals of the reader, and the commands the reader answers to.
    /// Implemented by <see cref="SRX300BarCodeScanner"/> (RS-232C) and
    /// <see cref="SRX300BarCodeScannerEthernet"/> (Ethernet), so the callers do not care which one is wired.
    /// </summary>
    public interface ISRX300BarCodeScanner : IBarCodeScanner
    {
        /// <summary>TRIGGER output driving the reader IN terminal. The reader reads while this is on.</summary>
        bool TriggerSignal { get; set; }

        /// <summary>READ OK input, fed by an OUT terminal set to [OK].</summary>
        bool IsReadOk { get; }

        /// <summary>READ ERROR input, fed by an OUT terminal set to [ERROR].</summary>
        bool IsReadError { get; }

        /// <summary>BUSY input, fed by an OUT terminal set to [TRG BUSY].</summary>
        bool IsBusy { get; }

        /// <summary>Ends the read started by <see cref="IBarCodeScanner.Trigger"/>.</summary>
        bool StopTrigger();

        /// <summary>"RESET" command.</summary>
        bool Reset();

        /// <summary>"BCLR" command, clears the send buffer of the reader.</summary>
        bool ClearBuffer();
    }
}
