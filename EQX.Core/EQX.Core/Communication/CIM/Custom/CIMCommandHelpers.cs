using EQX.Core.Communication.CIM.Custom.WordArea;
using TOPENG_Device;

namespace EQX.Core.Communication.CIM.Custom
{
    public class CIMCommandHelpers
    {
        // After received FormattedProcessProgramSend BIT ON
        public static FormattedProcessProgramSendArea PPIDDownload()
        {
            return CIMCommandHelpers.PPIDDownloadRun();
        }
        
        // After received FormattedProcessProgramRequest BIT ON
        public static FormattedProcessProgramRequestArea GetParameterRequestInfor()
        {
            FormattedProcessProgramRequestArea fpprArea = new FormattedProcessProgramRequestArea();
            var fpprCommand = CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramRequest);
            fpprCommand.ReadCIMWords();

            fpprArea.FromCIMData(fpprCommand.FromCIMDataBuffer);

            return fpprArea;
        }

        public static FormattedProcessProgramSendArea PPIDDownloadRun()
        {
            var ppidDownloadCommand = CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramSend2);
            ppidDownloadCommand.ReadCIMWords();

            FormattedProcessProgramSendArea fppsArea = new FormattedProcessProgramSendArea();
            fppsArea.FromCIMData(ppidDownloadCommand.FromCIMDataBuffer);

            EquipEventDetail.Create(EquipEvent.ParameterTotal).Write(fppsArea.RmsParameterList);

            //CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramSend2).SetPLCBitOn();
            //CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramSend2).WaitForCIMBitOff();
            //CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramSend2).SetPLCBitOff();

            // Check 구문
            //CIMScenarioDispatcher.PPIDControlAck
            return fppsArea;
        }

    }
}