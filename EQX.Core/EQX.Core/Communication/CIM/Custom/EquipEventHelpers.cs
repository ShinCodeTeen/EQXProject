using EQX.Core.Common;
using EQX.Core.Communication.CIM.Custom.WordArea;
using log4net;
using Newtonsoft.Json.Linq;
using OpenCvSharp.Flann;
using System.Security.Cryptography;
using System.Text;
using TOPENG_Device;
using static EQX.Core.Communication.CIM.Custom.WordArea.PPIDListArea;

namespace EQX.Core.Communication.CIM.Custom
{
    public class EquipEventHelpers
    {
        /// <summary>
        /// Operator ID written to TrackOutOperatorID_1 of every CellCompPort (TrackOut) event.
        /// </summary>
        public static string TrackOutOperatorID { get; set; } = string.Empty;

        public static void RaiseAlarm(short[] alarmTotal)
        {
            var cimCommand = CIMCommandDetail.Create(CIMCommand.AlarmDescription);
            cimCommand.PLCWrite(alarmTotal);
        }
        public static void RaiseAlarm(int alarmId)
        {
            if (alarmId < 0) return;

            var cimCommand = CIMCommandDetail.Create(CIMCommand.AlarmDescription);
            cimCommand.ReadCIMWords();

            short[] alarmWords = new short[400];
            CIMAddressMap.ReadWords(Convert.ToInt32(cimCommand.CIMWordAddress, 16), cimCommand.CIMWordLength, alarmWords);

            int wordIndex = alarmId / 16;
            int bitIndex = alarmId % 16;

            alarmWords[wordIndex] |= (short)(1 << bitIndex);

            cimCommand.PLCWrite(alarmWords);
        }

        public static void ClearAlarm()
        {
            CIMCommandDetail.Create(CIMCommand.AlarmDescription).PLCWrite(new short[400]);
        }

        public static bool TPMLostReport(ETPMLossDesciption tpmLoss)
        {
            TPMLossArea tmpLossArea = new TPMLossArea
            {
                TPMLossCode = (int)tpmLoss,
                TPMLossDescp = tpmLoss.ToString()
            };

            EquipEventDetail.Create(EquipEvent.TPMLoss).Write(tmpLossArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.TPMLoss).SetPLCBitOn();

            EquipEventDetail.Create(EquipEvent.TPMLoss).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.TPMLoss).SetPLCBitOff();

            EquipEventDetail.Create(EquipEvent.TPMLossReady).SetPLCBitOff();

            return true;
        }

        public static bool PPIDChange(string ppidName)
        {
            bool result;

            EQPPPIDArea ppipArea = new EQPPPIDArea
            {
                EQPPPID = ppidName,
            };
            EquipEventDetail.Create(EquipEvent.PPIDChange).Write(ppipArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.PPIDChange).SetPLCBitOn();
            result = EquipEventDetail.Create(EquipEvent.PPIDChange).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.PPIDChange).SetPLCBitOff();

            return result;
        }

        public static bool PPIDCreate(string ppidName, int recipeNumber, string cimRecipeNumberWithText = "")
        {
            bool result = true;

            PPIDModeAndPPIDArea ppipArea = new PPIDModeAndPPIDArea
            {
                PPIDName = ppidName,
                PPIDMode = 1,
            };

            EquipEventDetail.Create(EquipEvent.PPIDModeAndPPIDUpdate).Write(ppipArea.ToCIMData());
            ParameterChange2Area parameterChangeArea = new ParameterChange2Area()
            {
                RecipeNumber = cimRecipeNumberWithText
            };
            if (string.IsNullOrEmpty(cimRecipeNumberWithText)) parameterChangeArea.RecipeNumber = $"{recipeNumber}O";

            EquipEventDetail.Create(EquipEvent.ParameterChange2).Write(parameterChangeArea.ToCIMData());

            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOff();

            return result;
        }

        public static bool PPIDDelete(string ppidName, string fromCIMRecipeNumberWithText = "")
        {
            bool result = true;

            PPIDModeAndPPIDArea ppipArea = new PPIDModeAndPPIDArea
            {
                PPIDName = ppidName,
                PPIDMode = 2,
            };

            EquipEventDetail.Create(EquipEvent.PPIDModeAndPPIDUpdate).Write(ppipArea.ToCIMData());

            ParameterChange2Area parameterChangeArea = new ParameterChange2Area
            {
                RecipeNumber = fromCIMRecipeNumberWithText,
            };
            EquipEventDetail.Create(EquipEvent.ParameterChange2).Write(parameterChangeArea.ToCIMData());

            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOff();

            return result;
        }

        public static bool ParameterRequestResponse(FormattedProcessProgramRequestArea fpprArea, string data)
        {
            short[] buf = new short[2];
            CIMScenarioDispatcher.EncodeAsciiToWords(data, ref buf, 0, 2);
            return ParameterInquiryResponse(fpprArea, buf);
        }
        public static bool ParameterInquiryResponse(FormattedProcessProgramRequestArea fpprArea, short[] data)
        {
            bool result = true;

            // ParameterWordSingleParameterUpdate(fpprArea.ReqPPIDIndex, data);
            PPIDModeAndPPIDArea ppipArea = new PPIDModeAndPPIDArea
            {
                PPIDName = fpprArea.ReqPPID,
                PPIDMode = 0,
            };
            EquipEventDetail.Create(EquipEvent.PPIDModeAndPPIDUpdate).Write(ppipArea.ToCIMData());
            CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramRequest).SetPLCBitOn();
            CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramRequest).WaitForCIMBitOff();
            CIMCommandDetail.Create(CIMCommand.FormattedProcessProgramRequest).SetPLCBitOff();

            return result;
        }

        /// <summary>
        /// Update single parameter to PARAMETER WORD / SET DATA ONLY
        /// </summary>
        /// <returns></returns>
        public static bool ParameterWordSingleParameterUpdate(int index, int value)
        {
            short[] buffer = new short[2];
            CIMScenarioDispatcher.EncodeInt32ToWords(value, ref buffer, 0);

            CIMAddressMap.WriteWords(CIMHelpers.GetParameterWordAddressInt(index), 2, buffer);
            return true;
        }

        /// <summary>
        /// Update single parameter to PARAMETER WORD / SET DATA ONLY
        /// </summary>
        /// <returns></returns>
        public static bool ParameterWordSingleParameterUpdate(int index, short[] buffer)
        {
            if (buffer.Count() != 2)
            {
                throw new Exception("buffer size must be 2 short");
            }

            CIMAddressMap.WriteWords(CIMHelpers.GetParameterWordAddressInt(index), 2, buffer);
            return true;
        }

        /// <summary>
        /// After write parameter 
        /// </summary>
        public static void ParameterChange(ParameterWordArea parameterArea, int recipeNumber)
        {
            parameterArea.PPIDMode = 3;
            EquipEventDetail.Create(EquipEvent.ParameterTotal).Write(parameterArea.ToCIMData());

            ParameterChange2Area parameterChangeArea = new ParameterChange2Area
            {
                RecipeNumber = $"{recipeNumber}C"
            };
            EquipEventDetail.Create(EquipEvent.ParameterChange2).Write(parameterChangeArea.ToCIMData());

            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOff();
        }

        public static void PPIDListInquiryResponse(string[] ppidList)
        {
            //if (ppidList.Count() > 100)
            //{
            //    throw new Exception("ppidList size must have exact 100 member");
            //}

            //for (int i = 0; i < ppidList.Length; i++)
            //{
            //    PPIDListSinglePPIDWrite(ppidList[i]);
            //}

            EquipEventDetail.Create(EquipEvent.CurrentEquipPPIDListResponse).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.CurrentEquipPPIDListResponse).WaitForCIMBitOff();
            EquipEventDetail.Create(EquipEvent.CurrentEquipPPIDListResponse).SetPLCBitOff();
        }

        public static bool PPIDListSinglePPIDWrite(string ppid, string recipeNumber, bool isClear = false)
        {
            bool result = int.TryParse(recipeNumber, out int index);
            if (result == false)
            {
                return false;
                throw new Exception("PPID Name format is not match");
            }

            short[] buf = new short[20];
            if (isClear == false) CIMScenarioDispatcher.EncodeAsciiToWords(ppid, ref buf, 0, 20);

            CIMAddressMap.WriteWords(CIMHelpers.GetPpidListWordAddressInt(index), 20, buf, false);
            return true;
        }

        public static bool SpecificValidation(int jigIndex, string jigID, ref string outCellID)
        {
            EquipEvent validRequest = EquipEvent.SpecificValidationRequest1 + jigIndex - 1;
            CIMCommand validData = CIMCommand.SpecificValidationDataSend1 + jigIndex - 1;

            // 1. Request SpecificValidation
            SpecificValidationRequestArea validationRequestArea = new()
            {
                OptionCode = "CHKBIMJIG",
                CellID = jigID,
            };

            bool result = true;

            EquipEventDetail.Create(validRequest).Write(validationRequestArea.ToCIMData());
            EquipEventDetail.Create(validRequest).SetPLCBitOn();
            LogManager.GetLogger("CIM").Info("Wait 'EquipEvent.SpecificValidationRequest' CIM Bit On");
            result = EquipEventDetail.Create(validRequest).WaitForCIMBitOn(60000);
            LogManager.GetLogger("CIM").Info("'EquipEvent.SpecificValidationRequest' CIM Bit On");
            EquipEventDetail.Create(validRequest).SetPLCBitOff();

            var validDataCommand = CIMCommandDetail.Create(validData);

            LogManager.GetLogger("CIM").Info("Wait 'CIMCommand.SpecificValidationDataSend' CIM Bit On");
            bool validTimeout = validDataCommand.WaitForCIMBitOn(60000) == false;
            LogManager.GetLogger("CIM").Info("'CIMCommand.SpecificValidationDataSend' CIM Bit On");

            if (validTimeout)
            {
                LogManager.GetLogger("CIM").Error($"SpecificValidationDataSend{jigIndex} TIMEOUT");
                return false;
            }

            Thread.Sleep(50);

            validDataCommand.ReadCIMWords();
            validDataCommand.SetPLCBitOn();
            validDataCommand.WaitForCIMBitOff(60000);
            validDataCommand.SetPLCBitOff();

            // 3. Data processing
            SpecificValidationDataSendArea dataSendArea = new SpecificValidationDataSendArea();
            dataSendArea.FromCIMData(validDataCommand.FromCIMDataBuffer);
            outCellID = dataSendArea.CellID;

            if (dataSendArea.ReplyStatus.ToUpper() == "FAIL")
            {
                LogManager.GetLogger("CIM").Error($"SpecificValidationDataSend{jigIndex} FAIL");
                return false;
            }

            return result;
        }

        public static bool CellTrackIn(int portID, string cellID, int readerId = 1, int trackInRRC = 0)
        {
            bool result = true;

            EquipEvent cellStartPortEvent = EquipEvent.CellStartPort1 + portID - 1;

            CellStartPortArea cellStartPortArea = new CellStartPortArea()
            {
                TrackInCellID = cellID,
                TrackInReaderID = readerId.ToString(),
                TrackInRRC = trackInRRC.ToString(),
            };

            EquipEventDetail.Create(cellStartPortEvent).Write(cellStartPortArea.ToCIMData());
            EquipEventDetail.Create(cellStartPortEvent).SetPLCBitOn();
            LogManager.GetLogger("CIM").Info("Wait 'EquipEvent.CellStartPort' CIM Bit On");
            result = EquipEventDetail.Create(cellStartPortEvent).WaitForCIMBitOn(10000);
            LogManager.GetLogger("CIM").Info("'EquipEvent.CellStartPort' CIM Bit On");
            EquipEventDetail.Create(cellStartPortEvent).SetPLCBitOff();

            return result;
        }

        public static CellJobProcessCimToPlcArea CellJobProcessConfirm(int jigIndex, string cellID, bool skipTracking = false , bool isAutoTrackoutIfNG = true)
        {
            EquipEvent cellCompPort = EquipEvent.CellCompPort1 + jigIndex - 1;
            CIMCommand cellJobProc = CIMCommand.CellJobProcess1 + jigIndex - 1;

            bool result = true;

            if (skipTracking == false)
            {
                result = CIMCommandDetail.Create(cellJobProc).WaitForCIMBitOn(10000);
            }

            if (result == false)
            {
                CellCompPortArea compPortTimeout = new CellCompPortArea()
                {
                    TrackOutCellID = cellID,
                    TrackOutOperatorID_1 = TrackOutOperatorID,
                    TrackOutJudge = "O",
                    TrackOutDescription = "CELL_VALIDATION_TIMEOUT",
                };

                if(isAutoTrackoutIfNG)
                {
                    EquipEventDetail.Create(cellCompPort).Write(compPortTimeout.ToCIMData());
                    EquipEventDetail.Create(cellCompPort).SetPLCBitOn();
                    EquipEventDetail.Create(cellCompPort).WaitForCIMBitOn(10000);
                    EquipEventDetail.Create(cellCompPort).SetPLCBitOff();
                }

                return new CellJobProcessCimToPlcArea()
                {
                    UserDefine_TrackOutDescription = compPortTimeout.TrackOutDescription,
                    UserDefine_TrackOutJudge = compPortTimeout.TrackOutJudge,
                    CellJobProcessCellID = compPortTimeout.TrackOutCellID,
                    CellJobProcessRCMD = ((int)ECellJobProcessRCMD.CellJobProcessCancel).ToString(),
                };
            }

            var cellProcCommand = CIMCommandDetail.Create(cellJobProc);
            cellProcCommand.ReadCIMWords();

            CellJobProcessCimToPlcArea cellJobProcess = new CellJobProcessCimToPlcArea();
            cellJobProcess.FromCIMData(cellProcCommand.FromCIMDataBuffer);

            CIMCommandDetail.Create(cellJobProc).SetPLCBitOnAndAutoOff(500);

            return cellJobProcess;
        }

        public static CellJobProcessCimToPlcArea CellJobProcessConfirm(int jigIndex, string cellID, ref bool isTimeout, bool skipTracking = false, bool isAutoTrackoutIfNG = true)
        {
            EquipEvent cellCompPort = EquipEvent.CellCompPort1 + jigIndex - 1;
            CIMCommand cellJobProc = CIMCommand.CellJobProcess1 + jigIndex - 1;

            bool result = true;

            if (skipTracking == false)
            {
                result = CIMCommandDetail.Create(cellJobProc).WaitForCIMBitOn(60000);
            }

            if (result == false)
            {
                isTimeout = true;
                CellCompPortArea compPortTimeout = new CellCompPortArea()
                {
                    TrackOutCellID = cellID,
                    TrackOutOperatorID_1 = TrackOutOperatorID,
                    TrackOutJudge = "O",
                    TrackOutDescription = "CELL_VALIDATION_TIMEOUT",
                };

                if (isAutoTrackoutIfNG)
                {
                    EquipEventDetail.Create(cellCompPort).Write(compPortTimeout.ToCIMData());
                    EquipEventDetail.Create(cellCompPort).SetPLCBitOn();
                    EquipEventDetail.Create(cellCompPort).WaitForCIMBitOn(10000);
                    EquipEventDetail.Create(cellCompPort).SetPLCBitOff();
                }

                return new CellJobProcessCimToPlcArea()
                {
                    UserDefine_TrackOutDescription = compPortTimeout.TrackOutDescription,
                    UserDefine_TrackOutJudge = compPortTimeout.TrackOutJudge,
                    CellJobProcessCellID = compPortTimeout.TrackOutCellID,
                    CellJobProcessRCMD = ((int)ECellJobProcessRCMD.CellJobProcessCancel).ToString(),
                };
            }

            var cellProcCommand = CIMCommandDetail.Create(cellJobProc);
            cellProcCommand.ReadCIMWords();

            CellJobProcessCimToPlcArea cellJobProcess = new CellJobProcessCimToPlcArea();
            cellJobProcess.FromCIMData(cellProcCommand.FromCIMDataBuffer);

            CIMCommandDetail.Create(cellJobProc).SetPLCBitOnAndAutoOff(500);

            return cellJobProcess;
        }

        public static bool CellTrackOut(int jigIndex, CellJobProcessCimToPlcArea cellJobProcess, bool isFail = false, MaterialAssemblyPlcToCimArea? materialAssemblyArea = null)
        {
            bool result = true;
            CellCompPortArea compPortArea = new CellCompPortArea()
            {
                TrackOutJudge = string.IsNullOrEmpty(cellJobProcess.UserDefine_TrackOutJudge) == false ? cellJobProcess.UserDefine_TrackOutJudge : "G", // GOOD
                TrackOutDescription = string.IsNullOrEmpty(cellJobProcess.UserDefine_TrackOutDescription) == false ? cellJobProcess.UserDefine_TrackOutDescription : "",
                TrackOutCellID = cellJobProcess.CellJobProcessCellID,
                TrackOutOperatorID_1 = TrackOutOperatorID,
                TrackOutProductID = cellJobProcess.CellJobProcessProductID,
                TrackOutStepID = cellJobProcess.CellJobProcessStepID,
            };

            if (materialAssemblyArea != null)
            {
                EquipEvent materialCellCompPort = EquipEvent.MaterialCellCompPort1 + jigIndex - 1;
                short[] buffer = materialAssemblyArea.ToCIMData().Take(new Range(100, 220)).ToArray();
                EquipEventDetail.Create(materialCellCompPort).Write(buffer);
            }

            EquipEvent cellCompPort = EquipEvent.CellCompPort1 + jigIndex - 1;
            EquipEventDetail.Create(cellCompPort).WriteAndBitOnOff(compPortArea.ToCIMData());

            //if (cellJobProcess.CellJobProcessRCMD == $"{(int)ECellJobProcessRCMD.CellJobProcessCancel}")
            //{
            //    result = false;
            //}

            return result;
        }

        public static bool CellTrackOut(int jigIndex, CellJobProcessCimToPlcArea cellJobProcess, bool isFail = false, List<MaterialAssemblyPlcToCimArea?> materialAssemblyAreas = null)
        {
            bool result = true;

            if (cellJobProcess == null)
            {
                return false;
            }

            CellCompPortArea compPortArea = new CellCompPortArea()
            {
                TrackOutJudge = string.IsNullOrEmpty(cellJobProcess.UserDefine_TrackOutJudge) == false ? cellJobProcess.UserDefine_TrackOutJudge : "G", // GOOD
                TrackOutDescription = string.IsNullOrEmpty(cellJobProcess.UserDefine_TrackOutDescription) == false ? cellJobProcess.UserDefine_TrackOutDescription : "",
                TrackOutCellID = cellJobProcess.CellJobProcessCellID,
                TrackOutOperatorID_1 = TrackOutOperatorID,
                TrackOutProductID = cellJobProcess.CellJobProcessProductID,
                TrackOutStepID = cellJobProcess.CellJobProcessStepID,
            };

            short[] buffer = new short[0];
            for (int i = 0; i < materialAssemblyAreas.Count; i++)
            {
                if (materialAssemblyAreas[i] != null)
                {
                    buffer = buffer.Concat(materialAssemblyAreas[i].ToCIMData().Take(new Range(100, 220)).ToArray()).ToArray();
                }
            }

            // TODO: Xu ly truong hop materialAssemblyAreas co null
            EquipEvent materialCellCompPort = EquipEvent.MaterialCellCompPort1_2 + jigIndex - 1;
            if (buffer.Length == EquipEventDetail.Create(materialCellCompPort).PLCWordLength)
                EquipEventDetail.Create(materialCellCompPort).Write(buffer);

            EquipEvent cellCompPort = EquipEvent.CellCompPort1 + jigIndex - 1;
            EquipEventDetail.Create(cellCompPort).Write(compPortArea.ToCIMData());
            EquipEventDetail.Create(cellCompPort).SetPLCBitOn();
            EquipEventDetail.Create(cellCompPort).WaitForCIMBitOn();
            EquipEventDetail.Create(cellCompPort).SetPLCBitOff();

            //if (cellJobProcess.CellJobProcessRCMD == $"{(int)ECellJobProcessRCMD.CellJobProcessCancel}")
            //{
            //    result = false;
            //}

            return result;
        }

        public static bool MaterialKitting(MaterialKittingPlcToCimArea materialKittingPlcToCimArea)
        {
            materialKittingPlcToCimArea.CEID = (short)EMaterialKittingCEID.KITTING;

            EquipEventDetail.Create(EquipEvent.KittingorCancel1).Write(materialKittingPlcToCimArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.KittingorCancel1).SetPLCBitOn();
            bool result = EquipEventDetail.Create(EquipEvent.KittingorCancel1).WaitForCIMBitOn(30000);
            EquipEventDetail.Create(EquipEvent.KittingorCancel1).SetPLCBitOff();

            return result;
        }

        public static bool MaterialCancel(MaterialKittingPlcToCimArea materialKittingPlcToCimArea)
        {
            materialKittingPlcToCimArea.CEID = (short)EMaterialKittingCEID.KITTING_CANCEL;

            EquipEventDetail.Create(EquipEvent.KittingorCancel1).Write(materialKittingPlcToCimArea.ToCIMData());

            EquipEventDetail.Create(EquipEvent.KittingorCancel1).SetPLCBitOn();
            bool result = EquipEventDetail.Create(EquipEvent.KittingorCancel1).WaitForCIMBitOn(30000);
            EquipEventDetail.Create(EquipEvent.KittingorCancel1).SetPLCBitOff();

            return result;
        }

        public static void MaterialInfoSendKitting(MaterialKittingPlcToCimArea materialKittingPlcToCimArea)
        {
            EquipEventDetail.Create(EquipEvent.MaterialLocationUpdate1).Write(materialKittingPlcToCimArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialLocationUpdate1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialLocationUpdate1).WaitForCIMBitOn(30000);
            EquipEventDetail.Create(EquipEvent.MaterialLocationUpdate1).SetPLCBitOff();

            MaterialPortStateItemArea area = new MaterialPortStateItemArea()
            {
                Type = materialKittingPlcToCimArea.Type,
                LST = "1",  // MOUNT
                ID = materialKittingPlcToCimArea.BatchID,
                LoaderNo = Convert.ToInt16(materialKittingPlcToCimArea.PortID),
                Usage = (short)materialKittingPlcToCimArea.RemainQty,
            };

            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).Write(area.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).SetPLCBitOff();
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).SetPLCBitOn();
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).WaitForCIMBitOff(30000);
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).SetPLCBitOff();
        }

        public static void MaterialInfoSendCancel(MaterialKittingPlcToCimArea materialKittingPlcToCimArea)
        {
            EquipEventDetail.Create(EquipEvent.MaterialShortage1).Write(materialKittingPlcToCimArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialShortage1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialShortage1).WaitForCIMBitOn(30000);
            EquipEventDetail.Create(EquipEvent.MaterialShortage1).SetPLCBitOff();

            MaterialPortStateItemArea area = new MaterialPortStateItemArea()
            {
                Type = "",
                LST = "3",  // UNMOUNT
                ID = "",
                LoaderNo = Convert.ToInt16(materialKittingPlcToCimArea.PortID),
                Usage = 0,
            };

            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).Write(area.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialKittingPlcToCimArea.PortID) - 1).SetPLCBitOff();

            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).SetPLCBitOn();
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).WaitForCIMBitOff(30000);
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).SetPLCBitOff();
        }

        public static void MaterialInfoSendAssembly(MaterialAssemblyPlcToCimArea materialAssemblyPlcToCimArea)
        {
            EquipEventDetail.Create(EquipEvent.MaterialAssembleProcess1_1).Write(materialAssemblyPlcToCimArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialAssembleProcess1_1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialAssembleProcess1_1).WaitForCIMBitOn(3000);
            EquipEventDetail.Create(EquipEvent.MaterialAssembleProcess1_1).SetPLCBitOff();

            MaterialPortStateItemArea area = new MaterialPortStateItemArea()
            {
                Type = materialAssemblyPlcToCimArea.Type,
                LST = "1",  // MOUNT
                ID = materialAssemblyPlcToCimArea.BatchID,
                LoaderNo = Convert.ToInt16(materialAssemblyPlcToCimArea.PortID),
                Usage = (short)materialAssemblyPlcToCimArea.RemainQty,
            };

            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialAssemblyPlcToCimArea.PortID) - 1).Write(area.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialAssemblyPlcToCimArea.PortID) - 1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialAssemblyPlcToCimArea.PortID) - 1).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialPortState1 + Convert.ToInt16(materialAssemblyPlcToCimArea.PortID) - 1).SetPLCBitOff();

            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).SetPLCBitOn();
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).WaitForCIMBitOff(30000);
            CIMCommandDetail.Create(CIMCommand.MaterialInfoSend1).SetPLCBitOff();
        }

        public static void MaterialWarning(MaterialKittingPlcToCimArea materialKittingPlcToCimArea)
        {
            EquipEventDetail.Create(EquipEvent.MaterialWarning1).Write(materialKittingPlcToCimArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.MaterialWarning1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.MaterialWarning1).WaitForCIMBitOn(3000);
            EquipEventDetail.Create(EquipEvent.MaterialWarning1).SetPLCBitOff();
        }

        public static void WriteEcmSingle(int index, int value)
        {
            short[] buffer = new short[2];
            CIMScenarioDispatcher.EncodeInt32ToWords(value, ref buffer, 0);
            CIMAddressMap.WriteWords(CIMHelpers.GetEcmWordAddressInt(index), 2, buffer, false);
        }

        public static void EquipmentConstantParameterChanged(int index, int value)
        {
            WriteEcmSingle(index, value);

            EquipEventDetail.Create(EquipEvent.EquipmentConstantParameterChangeEvent).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.EquipmentConstantParameterChangeEvent).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.EquipmentConstantParameterChangeEvent).SetPLCBitOff();
        }

        /// <summary>
        /// Ghi nhiều ECM trong 1 lần WriteWords (key: ECM index bắt đầu từ 1, value: giá trị) rồi báo Change event 1 lần.
        /// Các ECM index không có trong ecmValues giữ nguyên giá trị hiện tại trong buffer ghi.
        /// </summary>
        public static void EquipmentConstantParameterAllChanged(IReadOnlyDictionary<int, int> ecmValues)
        {
            if (ecmValues == null || ecmValues.Count == 0) return;

            int startWord = CIMHelpers.GetEcmWordAddressInt(1);
            int count = CIMHelpers.GetEcmWordAddressInt(ecmValues.Keys.Max()) + 2 - startWord;

            var buffer = new short[count];
            Array.Copy(MPLC.PLCWriteValue_W, startWord, buffer, 0, count);
            foreach (var ecm in ecmValues)
            {
                CIMScenarioDispatcher.EncodeInt32ToWords(ecm.Value, ref buffer, CIMHelpers.GetEcmWordAddressInt(ecm.Key) - startWord);
            }
            CIMAddressMap.WriteWords(startWord, count, buffer);

            EquipEventDetail.Create(EquipEvent.EquipmentConstantParameterChangeEvent).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.EquipmentConstantParameterChangeEvent).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.EquipmentConstantParameterChangeEvent).SetPLCBitOff();
        }

        public static void WriteEcmAll()
        {
            // 추후 이걸로 어드레스 가지고 오는거로 변경 필요.
            //CIMEventItemMap.GetEventItemWordRange(EquipEvent.CellIDReadingResult1, out string startD, out int lengthWords);
            const int count = 320;
            var buf = new short[count];

            // TEST
            CIMScenarioDispatcher.EncodeInt32ToWords(1000, ref buf, 0);
            CIMScenarioDispatcher.EncodeInt32ToWords(2000, ref buf, 2);
            CIMScenarioDispatcher.EncodeInt32ToWords(3000, ref buf, 4);
            CIMScenarioDispatcher.EncodeInt32ToWords(4000, ref buf, 6);

            int w = CIMAddressMap.GetWriteWordIndexFromDAddress("DA1C4");
            CIMAddressMap.WriteWords(w, count, buf);
        }

        /// <summary>
        /// 전체 FDC 항목 업데이트
        /// </summary>
        public static void WriteFdcItem()
        {
            const int count = 1129;
            var buf = new short[count];

            // TEST
            // Cell ID
            CIMScenarioDispatcher.EncodeAsciiToWords("TEST_CELLID", ref buf, 0, 20);
            CIMScenarioDispatcher.EncodeInt32ToWords(123, ref buf, 20);
            CIMScenarioDispatcher.EncodeInt32ToWords(456, ref buf, 22);
            CIMScenarioDispatcher.EncodeInt32ToWords(1123, ref buf, 24);

            int w = CIMAddressMap.GetWriteWordIndexFromDAddress("DAFD4");
            CIMAddressMap.WriteWords(w, count, buf, false);
        }

        public static void EquipFunctionChange(EquipFunctionChangeEventArea functionChangeArea)
        {
            EquipEventDetail.Create(EquipEvent.EquipFunctionChangeEvent).Write(functionChangeArea.ToCIMData());
            EquipEventDetail.Create(EquipEvent.EquipFunctionChangeEvent).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.EquipFunctionChangeEvent).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.EquipFunctionChangeEvent).SetPLCBitOff();
        }

        public static void EquipStateReport(EquipState equipState)
        {
            CIMAddressMap.WriteWordSingle("D2C", equipState.IsAvailable ? (short)'2' : (short)'1');
            CIMAddressMap.WriteWordSingle("D2D", equipState.IsInterlock ? (short)'1' : (short)'2');
            CIMAddressMap.WriteWordSingle("D2E", equipState.IsRunning & equipState.IsInterlock == false & equipState.IsAvailable ? (short)'2' : (short)'1');
            CIMAddressMap.WriteWordSingle("D2F", equipState.IsCellInEquip ? (short)'2' : (short)'1');
            CIMAddressMap.WriteWordSingle("D30", (short)'2');
            CIMAddressMap.WriteWordSingle("D31", (short)'2');
            CIMAddressMap.WriteWordSingle("D32", (short)'2');
        }

        public static void ProcessControlDTOReply(int[] apcValues, int portId, string byWHO, string moduleID, int recipeNumber)
        {
            if (portId <= 0)
                throw new ArgumentException($"portId không hợp lệ. Yêu cầu >= 1.");
            if (apcValues.Length > APCWordArea.TOTAL_WORDS)
                throw new ArgumentException($"Độ dài mảng dữ liệu không hợp lệ. Yêu cầu <= {APCWordArea.TOTAL_WORDS} Words.");

            ProcessControlDataCreateDeleteArea pcdcdArea = new ProcessControlDataCreateDeleteArea();
            pcdcdArea.ByWho = byWHO;
            pcdcdArea.ModuleID = moduleID;

            if (byWHO == "EQP")
            {
                APCWordArea apcArea = new APCWordArea();
                apcArea.APCs = apcValues;

                EquipEventDetail.Create(EquipEvent.APCWordTotal).Write(apcArea.ToCIMData());
            }

            EquipEventDetail.Create(EquipEvent.ProcessControlDataCreateDelete1 + portId - 1).Write(pcdcdArea.ToCIMData());

            EquipEventDetail.Create(EquipEvent.ProcessControlDataCreateDelete1 + portId - 1).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.ProcessControlDataCreateDelete1 + portId - 1).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.ProcessControlDataCreateDelete1 + portId - 1).SetPLCBitOff();

            int apcStartIndex = 2; // Start index trên RMS TOTAL WORD
            for (int i = 0; i < apcValues.Length; i++)
            {
                ParameterWordSingleParameterUpdate(apcStartIndex + i, apcValues[i]);
            }

            ParameterChange2Area parameterChangeArea = new ParameterChange2Area()
            {
            };
            parameterChangeArea.RecipeNumber = $"{recipeNumber}C";

            EquipEventDetail.Create(EquipEvent.ParameterChange2).Write(parameterChangeArea.ToCIMData());

            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).WaitForCIMBitOn();
            EquipEventDetail.Create(EquipEvent.ParameterChange2).SetPLCBitOff();
        }

        public static bool OperatorLogin(string opID, string opPW)
        {
            return OperatorLoginOut(opID, opPW, true);
        }

        public static bool OperatorLogout(string opID, string opPW)
        {
            return OperatorLoginOut(opID, opPW, false);
        }

        private static bool OperatorLoginOut(string opID, string opPW, bool isLogin)
        {
            bool result = true;
            OperatorLogInformationArea loginInfor = new OperatorLogInformationArea()
            {
                OPID = opID,
                OPPW = opPW,
                Option = isLogin ? "LOGIN" : "LOGOUT"
            };

            EquipEventDetail.Create(EquipEvent.OperatorLogInfomation).Write(loginInfor.ToCIMData());
            EquipEventDetail.Create(EquipEvent.OperatorLogInfomation).SetPLCBitOn();
            EquipEventDetail.Create(EquipEvent.OperatorLogInfomation).WaitForCIMBitOn(30000);
            EquipEventDetail.Create(EquipEvent.OperatorLogInfomation).SetPLCBitOff();

            var approveCommand = CIMCommandDetail.Create(CIMCommand.EquipApproveProcess);
            result = approveCommand.WaitForCIMBitOn(30000);
            if (!result) return result;

            approveCommand.ReadCIMWords();

            EquipApproveProcessReceiveArea approveArea = new EquipApproveProcessReceiveArea();
            approveArea.FromCIMData(approveCommand.FromCIMDataBuffer);

            return approveArea.RCMD == "31"; // "31" : PASS | "32" : FAIL
        }
    }
}
