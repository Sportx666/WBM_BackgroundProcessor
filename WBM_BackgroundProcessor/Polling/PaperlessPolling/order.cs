using Newtonsoft.Json;
using NLog;
using NLog.Web;
using OfficeOpenXml.Style;
using System.Diagnostics.Eventing.Reader;
using WBM_BackgroundProcessor.DataLookups;
using WBM_BackgroundProcessor.Helpers;
using WBM_BackgroundProcessor.Models;
using WBM_BackgroundProcessor.Models.DataHolders;
using WBM_BackgroundProcessor.Models.Excel;
using WBM_BackgroundProcessor.Models.Paperless_DB;
using wbm_common.DataObjects;
using wbm_common.NonDatabaseObjects;
using wbm_common.NonDatabaseObjects;
using wbm_common.Paperless_DB_DataObjects;
using static WBM_BackgroundProcessor.Models.Excel.ExcelExtraction;

namespace WBM_BackgroundProcessor.Polling.PaperlessPolling
{
    public class order
    {
        public class Poll
        {
            public enum OrderEnum
            {
                Excel = 0,
                TriggerRows = 1,
                AwaitingTable = 2,
                OneValue = 3
            }
            private static Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();
            public TRIGGER_PICK_HEAD_DW trigger_record;

            Boolean CanDeleteTriggerRecord = false;
            Boolean PreviousCanDeleteTriggerRecord = false;
            Boolean PreviousCanProcessTriggerRecord = false;
            public Boolean LoadOwnerDataRequired = true;

            int CurrentSiteID = 0;
            int CurrentCompanyID = 0;
            int CurrentOwnerID = 0;
            string Site = "";
            string PreviousSiteName = "";
            string Owner = "";
            string PreviousOwner = "";
            Owner.dbRow CurrentOwner_dbRow = null;

            public OrderDataHolder CurrentOdh = null;
            string CurrentCustomerAddressCustomerNumber = "";

            public List<ActionRateCode.dbRow> ListActionRateCode = null;
            public List<CustomerAddressDefault.dbRow> ListCustomerAddressDefault = null;
            public List<CustomOptions.dbRow> ListCustomOptions = null;
            public List<CustomOptions.dbRow> ListCustomOptionsForOwner = null;
            int CustomOptionsCurrentOwnerID = 0;
            public List<ConnoteFee.dbRow> ListConnoteFee = null;
            public List<PriorityOrder.dbRow> ListPriorityOrder = null;
            Dictionary<string, ZoneProcessing.dbRow> DictZoneProcessing = new Dictionary<string, ZoneProcessing.dbRow>();
            public List<ProcessingRule.dbRow> ListProcessingRule = null;
            public List<RateCollection.dbRow> ListRateCollection = null;
            public List<RateFunction.dbRow> ListRateFunction = null;
            Dictionary<int, int> DictRateFunctionSortOrder = new Dictionary<int, int>();
            public List<RateCode.dbRow> ListRateCode = null;
            public List<TableRate.dbRow> ListTableRate = null;
            public List<Carrier.dbRow> ListCarrier = null;
            List<WBM_PALLET_DW_ASATINSERT> ListPalletDWAsAtInsert = null;
            List<string> ListPALNO = null;

            public Paperless_DB.PaperlessDatabase Paperless_DB;
            public CommonAPI CAPI = new CommonAPI();

            public Poll(Paperless_DB.PaperlessDatabase paperless_DB)
            {
                Paperless_DB = paperless_DB;
            }

            public List<WBM_BackgroundProcessor.Models.Excel.TransExcel.Trans> ListTrans = new List<WBM_BackgroundProcessor.Models.Excel.TransExcel.Trans>();

            public int OrderCount = 0;
            WBM_BackgroundProcessor.Models.Excel.TransExcel excelReport;
            Dictionary<string, List<EERow>> ValuesFromExcel;
            bool genExcel = false;
            bool oneValue = false;
            public List<(string, string)> OrdersThatDidntComplete = new List<(string, string)>();
            public List<string> toSkip = new List<string>();

            public async Task PollTriggerTable(OrderEnum ordEnm)
            {
                OrdersThatDidntComplete = new List<(string, string)>();
                switch (ordEnm)
                {
                    case OrderEnum.OneValue:
                        genExcel = true;
                        oneValue = true;
                        excelReport = new Models.Excel.TransExcel();
                        pickhead_dw = await ReadPickHeadFromDB();
                        if (!pickhead_dw.IsSuccess || pickhead_dw.Value.Count() == 0)
                        {
                            Console.WriteLine("Cannot read Order " + trigger_record.KEYID);
                            break;
                        }
                        trigger_record.KEYID = pickhead_dw.Value[0].KEYID;
                        if (!toSkip.Contains(trigger_record.KEYID))
                            await ProcessTPHDW(trigger_record);
                        toSkip.Add(trigger_record.KEYID);
                        //ProduceExcel();
                        break;
                    case OrderEnum.Excel:
                        genExcel = true;
                        excelReport = new Models.Excel.TransExcel();
                        ValuesFromExcel = ExcelExtraction.ExtractOrder();
                        foreach (string ckeyid in ValuesFromExcel.Keys)
                        {
                            trigger_record = new TRIGGER_PICK_HEAD_DW { KEYID = ckeyid };
                            pickhead_dw = await ReadPickHeadFromDB();
                            if (!pickhead_dw.IsSuccess || pickhead_dw.Value.Count() == 0)
                            {
                                OrdersThatDidntComplete.Add((ckeyid, "Unable to read Pick Head"));
                                continue;
                            }
                            trigger_record.KEYID = pickhead_dw.Value[0].KEYID;
                            await ProcessTPHDW(trigger_record);
                        }
                        ProduceExcel();
                        break;
                    case OrderEnum.TriggerRows:
                        // Single order

                        genExcel = true;
                        TRIGGER_PICK_HEAD_DW mtr = new TRIGGER_PICK_HEAD_DW();
                        mtr.KEYID = "BLA_07690SO43050";
                        await ProcessTPHDW(mtr);
                        ProduceExcel();

                        // Process from List 

                        List<string> ListOrderNumbers = new List<string>();

                        foreach (string orderNumber in ListOrderNumbers)
                        {
                            mtr.KEYID = orderNumber;
                            await ProcessTPHDW(mtr);
                        }
                        ProduceExcel();

                        // Process from db
                      Result<List<TRIGGER_PICK_HEAD_DW>> rtrigger_pickhead_dw = await Paperless_DB.TRIGGER_PICK_HEAD_DW_List();

                        if (rtrigger_pickhead_dw.IsSuccess)
                        {
                            foreach (TRIGGER_PICK_HEAD_DW my_trigger_record in rtrigger_pickhead_dw.Value)
                            {
                                await ProcessTPHDW(my_trigger_record);
                            }
                        }

                        ProduceExcel();

                        break;
                    case OrderEnum.AwaitingTable:
                        if (ReadAllAwaitingRowsFromAPI())
                        {
                            foreach (AwaitingPickHeadDW.dbRow AwtRw in AllAwaitingPickHeadDW)
                            {
                                trigger_record = new TRIGGER_PICK_HEAD_DW { KEYID = AwtRw.KEYID };
                                pickhead_dw = await ReadPickHeadFromDB();
                                if (!pickhead_dw.IsSuccess || pickhead_dw.Value.Count() == 0)
                                    continue;
                                trigger_record.KEYID = pickhead_dw.Value[0].KEYID;
                                await ProcessTPHDW(trigger_record);
                                // if successful delete from awaiting table?
                            }
                        }
                        break;
                }
            }

            DateTime now = DateTime.MinValue;
            public Result<List<PICK_HEAD_DW>> pickhead_dw = null;
            private async Task ProcessTPHDW(TRIGGER_PICK_HEAD_DW my_trigger_record)
            {
                CanDeleteTriggerRecord = true;
                bool CanProcessTriggerRecord = true;
                now = DateTime.Now;

                trigger_record = my_trigger_record;

                Boolean ProcessedSuccessfully = false;

                // Can Process trigger record
                if (CanProcess())
                {
                    if (await ReadRecord())
                    {
                        if (await HasNoTransactionXref())
                        {
                            if (IsOrderReadyToProcess())
                            {
                                if (DoTranslations())
                                {
                                    if (ReadFromAPI())
                                    {
                                        if (await ProcessRecord())
                                        {
                                            //if (!genExcel)
                                            {
                                               // if (await Cost_Order())
                                               // {
                                                    ProcessedSuccessfully = true;
                                                    SaveFunction();
                                              //  }
                                              //  else
                                              //      OrdersThatDidntComplete.Add((trigger_record.KEYID, failedErrorMessage));
                                            }
                                        }
                                    }
                                }
                            }
                            else if (!genExcel && ReadAwaitingRowsFromAPI())
                            {
                                if (PutInAwaitingDbTable())
                                {
                                    CanDeleteTriggerRecord = true;
                                }
                            }
                            else
                                OrdersThatDidntComplete.Add((trigger_record.KEYID, failedErrorMessage));
                        }
                        else
                        {
                            OrdersThatDidntComplete.Add((trigger_record.KEYID, failedErrorMessage));
                            // here we have already processed a transaction with this order so we're just going to delete it
                            CanDeleteTriggerRecord = true;
                        }
                    }
                    else
                        OrdersThatDidntComplete.Add((trigger_record.KEYID, failedErrorMessage));
                }
                else
                {
                    OrdersThatDidntComplete.Add((trigger_record.KEYID, failedErrorMessage));
                    CanProcessTriggerRecord = false;
                }

                CanDeleteTriggerRecord = false;
                if (CanDeleteTriggerRecord && !genExcel)
                {
                    // Delete trigger record
                    Result<int> deleted_trigger = await Paperless_DB.TRIGGER_PICK_HEAD_DW_Delete(my_trigger_record);
                }

                Console.WriteLine(trigger_record.KEYID + " : " + ProcessedSuccessfully);
            }
            private bool PutInAwaitingDbTable()
            {
                AwaitingPickHeadDW APO = new AwaitingPickHeadDW();
                APO.CalledFrom = GS.selfName;
                APO.ChangedTime = DateTime.Now;
                if (CurrentAwaitingPickHeadDW.Count() == 1)
                {
                    CurrentAwaitingPickHeadDW[0].LastUpdatedDate = APO.ChangedTime;
                    APO.dbRow_instance = CurrentAwaitingPickHeadDW[0];
                    return CAPI.SaveToAPI(APO, "/api/AwaitingPickHeadDWSave");
                }
                else
                {
                    AwaitingPickHeadDW.dbRow AwtPO = new AwaitingPickHeadDW.dbRow();
                    AwtPO.ID = 0;
                    AwtPO.InsertedDate = APO.ChangedTime;
                    AwtPO.LastUpdatedDate = null;
                    AwtPO.KEYID = trigger_record.KEYID;
                    APO.dbRow_instance = AwtPO;

                    return CAPI.SaveToAPI(APO, "/api/AwaitingPickHeadDWSave");
                }
            }
            List<AwaitingPickHeadDW.dbRow> CurrentAwaitingPickHeadDW;
            private bool ReadAwaitingRowsFromAPI()
            {
                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(new wbm_common.DataObjects.AwaitingPickHeadDW.Search
                {
                    KEYID = trigger_record.KEYID,
                    SearchMode = wbm_common.DataObjects.AwaitingPickHeadDW.Search.SearchModeType.KeyID
                });
                response = CAPI.FetchFromAPIWithKeyID(jsonString, "AwaitingPickHeadDWSearch");
                if (response == null)
                {
                    logger.Error("order ReadAwaitingRowsFromAPI KEYID returned error: " + trigger_record.KEYID);
                    return false;
                }
                else
                {
                    try
                    {
                        CurrentAwaitingPickHeadDW = JsonConvert.DeserializeObject<List<AwaitingPickHeadDW.dbRow>>(response);
                        if (CurrentAwaitingPickHeadDW.Count() > 1)
                        {
                            logger.Error("order ReadAwaitingRowsFromAPI should only have one row in the database, returned "
                                + CurrentAwaitingPickHeadDW.Count().ToString() + " rows");
                            return false;
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.Error("order ReadAwaitingRowsFromAPI " + ex);
                        return false;
                    }
                }
                return true;
            }
            List<AwaitingPickHeadDW.dbRow> AllAwaitingPickHeadDW;
            private bool ReadAllAwaitingRowsFromAPI()
            {
                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(new wbm_common.DataObjects.AwaitingPickHeadDW.Search
                {
                    SearchMode = wbm_common.DataObjects.AwaitingPickHeadDW.Search.SearchModeType.Undefined
                });
                response = CAPI.FetchFromAPIWithKeyID(jsonString, "AwaitingPickHeadDWSearch");
                if (response == null)
                {
                    logger.Error("order ReadAllAwaitingRowsFromAPI returned error");
                    return false;
                }
                else
                {
                    try
                    {
                        AllAwaitingPickHeadDW = JsonConvert.DeserializeObject<List<AwaitingPickHeadDW.dbRow>>(response);
                    }
                    catch (Exception ex)
                    {
                        logger.Error("order ReadAllAwaitingRowsFromAPI " + ex);
                        return false;
                    }
                }
                return true;
            }
            private async Task<bool> ProcessRecord()
            {
                // We've read the PICK.HEAD record; need to create order data holder and read in other required data
                CurrentOdh = new OrderDataHolder(CurrentCompanyID, CurrentSiteID, CurrentOwnerID);
                CurrentOdh.addDebug = genExcel || oneValue;
                CurrentOdh.PickHeadDW = pickhead_dw.Value[0];

                if (await GatherData())
                {
                    // Check and see if we have a customer address record and if not, create one
                    if (CurrentOdh.CustomerAddress == null && CurrentCustomerAddressCustomerNumber != null && !(CurrentOdh.PickHeadDW.CUST_NO ?? "").Contains("null"))
                    {
                        // We won't use the new address in order processing; this is being created so that staff can then populate
                        // with any processing flags needed, and will be used for future orders.
                        if (!CreateNewCustomerAddress())
                        {
                            OrdersThatDidntComplete.Add((trigger_record.KEYID, "Failed to create Customer Address"));
                            return false;
                        }
                    }
                    else if (CurrentOdh.CustomerAddress != null && CurrentCustomerAddressCustomerNumber != null && !(CurrentOdh.PickHeadDW.CUST_NO ?? "").Contains("null") && !isAddressDataSame())
                    {
                        if (!updateAddress())
                        {
                            OrdersThatDidntComplete.Add((trigger_record.KEYID, "Failed to update Customer Address"));
                            return false;
                        }
                    }

                    // Set Owner flags
                    SetOwnerFlags_ForODH();

                    if (CurrentOdh.ProcessOrder())
                        return true;
                    else
                    {
                        OrdersThatDidntComplete.Add((trigger_record.KEYID, CurrentOdh.failedErrorMessage));
                        return false;
                    }
                }
                OrdersThatDidntComplete.Add((trigger_record.KEYID, "Order database rows failed to read from API, " + failedErrorMessage));
                return false;
            }
            private string failedErrorMessage = "";

            private bool isAddressDataSame()
            {
                return CurrentOdh.CustomerAddress.CustomerID == (CurrentOdh.PickHeadDW.CUST_NO ?? "")
                    && CurrentOdh.CustomerAddress.Name == (CurrentOdh.PickHeadDW.CUST_NAME ?? "")
                    && CurrentOdh.CustomerAddress.AddressLine1 == (CurrentOdh.PickHeadDW.CUST_ST1 ?? "")
                    && CurrentOdh.CustomerAddress.AddressLine2 == (CurrentOdh.PickHeadDW.CUST_ST2 ?? "")
                    && CurrentOdh.CustomerAddress.AddressLine3 == (CurrentOdh.PickHeadDW.CUST_ST3 ?? "")
                    && CurrentOdh.CustomerAddress.Suburb == (CurrentOdh.PickHeadDW.CUST_SUB ?? "")
                    && CurrentOdh.CustomerAddress.State == (CurrentOdh.PickHeadDW.STATE_CODE ?? "")
                    && CurrentOdh.CustomerAddress.PostCode == (CurrentOdh.PickHeadDW.CUST_PCODE ?? "");
            }
            private bool updateAddress()
            {
                CurrentOdh.CustomerAddress.CustomerID = (CurrentOdh.PickHeadDW.CUST_NO ?? "");
                CurrentOdh.CustomerAddress.Name = (CurrentOdh.PickHeadDW.CUST_NAME ?? "");
                CurrentOdh.CustomerAddress.AddressLine1 = (CurrentOdh.PickHeadDW.CUST_ST1 ?? "");
                CurrentOdh.CustomerAddress.AddressLine2 = (CurrentOdh.PickHeadDW.CUST_ST2 ?? "");
                CurrentOdh.CustomerAddress.AddressLine3 = (CurrentOdh.PickHeadDW.CUST_ST3 ?? "");
                CurrentOdh.CustomerAddress.Suburb = (CurrentOdh.PickHeadDW.CUST_SUB ?? "");
                CurrentOdh.CustomerAddress.State = (CurrentOdh.PickHeadDW.STATE_CODE ?? "");
                CurrentOdh.CustomerAddress.PostCode = (CurrentOdh.PickHeadDW.CUST_PCODE ?? "");
                CustomerAddress CurrentCustAdd = new CustomerAddress();
                CurrentCustAdd.dbRow_instance = CurrentOdh.CustomerAddress;
                CurrentCustAdd.CalledFrom = GS.selfName;
                CurrentCustAdd.ChangedTime = now;
                return CAPI.SaveToAPI(CurrentCustAdd, "/api/CustomerAddressSave");
            }

            private async Task<bool> GatherData()
            {
                Boolean rtnVal = true;

                //PW Data Warehouse tables
                if (!await List_PickDetail())
                    rtnVal = false;

                if (!await List_StockMove())
                    rtnVal = false;

                if (!await List_DbTrans())
                    rtnVal = false;

                if (!await List_Truck_Load())
                    rtnVal = false;

                // WBM Tables
                if (!await List_WBM_Stock())
                    rtnVal = false;

                if (oneValue)
                    CurrentOwner_dbRow = wbm_api.GetOwner_dbRow(CurrentOwnerID);

                if (!await CheckForMergedPallets_OnOtherOrders())
                    rtnVal = false;

                if (LoadOwnerDataRequired)
                {
                    CurrentOwner_dbRow = wbm_api.GetOwner_dbRow(CurrentOwnerID);

                    if (!await List_ActionRateCode())
                        rtnVal = false;

                    if (!await List_RateCode())
                        rtnVal = false;

                    if (!await List_TableRate())
                        rtnVal = false;

                    if (rtnVal)
                        LoadOwnerDataRequired = false;
                }

                if (!await List_ProcessingRule())
                    rtnVal = false;

                if (!await List_RateCollection())
                    rtnVal = false;

                if (!await Get_ZoneProcessing())
                    rtnVal = false;

                if (!await Get_CustomerAddress())
                    rtnVal = false;

                if (!await List_Pallet_AtInsert())
                    rtnVal = false;

                if (!await List_Pallet_R())
                    rtnVal = false;

                CurrentOdh.ListActionRateCode = ListActionRateCode;
                CurrentOdh.ListProcessingRule = ListProcessingRule;
                CurrentOdh.ListRateCollection = ListRateCollection;
                CurrentOdh.ListPalletAsInsert = ListPalletDWAsAtInsert;
                CurrentOdh.ListPALNO = ListPALNO;

                // Static data
                if (ListCustomerAddressDefault == null)
                    if (!await List_CustomerAddressDefault())
                        rtnVal = false;

                if (ListPriorityOrder == null)
                    if (!await List_PriorityOrder())
                        rtnVal = false;

                if (ListConnoteFee == null)
                    if (!await List_ConnoteFee())
                        rtnVal = false;

                if (ListCarrier == null)
                    if (!await List_Carrier())
                        rtnVal = false;

                if (ListCustomOptions == null)
                    if (!await List_CustomOptions())
                        rtnVal = false;

                if (ListRateFunction == null)
                    if (!await List_RateFunction())
                        rtnVal = false;

                CurrentOdh.ListCustomerAddressDefault = ListCustomerAddressDefault;
                CurrentOdh.ListPriorityOrder = ListPriorityOrder;
                CurrentOdh.ListConnoteFee = ListConnoteFee;
                CurrentOdh.ListCarrier = ListCarrier;
                CurrentOdh.DictRateFunctionSortOrder = DictRateFunctionSortOrder;

                return rtnVal;
            }

            private async Task<bool> CheckForMergedPallets_OnOtherOrders()
            {
                Boolean rtnVal = true;

                // Find any despatch merge pallets that were loaded on other orders

                // check the pallets on our order and see if any of them were on other orders

                List<string> ListDespTargetPalletNumber = new List<string>();

                List<string> ListOwnPallet_TRLoad = new List<string>();

                List<string> ListDespFoundPallet = new List<string>();

                List<string> ListOwnFoundPallet = new List<string>();

                foreach (STOCK_MOVE_DW sm in CurrentOdh.ListStockMoveDW)
                {
                    switch (sm.MOVE_TYPE)
                    {
                        case "DESP.MERGE":
                           // We're wanting the order that generates the move; CUST.NAME will be "To SSCC: pallet number"
                            if (sm.CUST_NAME.StartsWith("To SSCC:"))
                            {
                                string palno = sm.CUST_NAME.Substring(8).Trim();

                                if (!string.IsNullOrEmpty(palno))
                                {
                                    if (!ListDespTargetPalletNumber.Contains(palno))
                                        ListDespTargetPalletNumber.Add(palno);
                                }
                            }
                            break;
                        case "TR.LOAD":
                            if (!ListOwnPallet_TRLoad.Contains(sm.PAL_NO))
                            {
                                ListOwnPallet_TRLoad.Add(sm.PAL_NO);
                            }
                            break;
                    }
                }

                // PAllets merged onto other orders..

                #region Pallets merged to other orders
                if (ListDespTargetPalletNumber.Count > 0)
                {
                    Result<List<STOCK_MOVE_DW>> stockmove_dw = null;

                    stockmove_dw = await Paperless_DB.STOCK_MOVE_DW_ListByListPalNo(ListDespTargetPalletNumber);

                    if (stockmove_dw.IsSuccess && stockmove_dw.Value.Count > 0)
                    {
                        // We have records.. see if any TR.LOAD is for another order
                        foreach (STOCK_MOVE_DW sm in stockmove_dw.Value)
                        {
                            if (sm.MOVE_TYPE == "TR.LOAD" && sm.SITE_NO == Site)
                            {
                                // Remove # from string - if no # this returns the whole string anyway
                                string match_invno = sm.INV_NO.Split('#', 2)[0];

                                if (match_invno != pickhead_dw.Value[0].PHEAD_ID)
                                {
                                    // Different Order
                                    if (!ListDespFoundPallet.Contains(sm.PAL_NO))
                                        ListDespFoundPallet.Add(sm.PAL_NO); 
                                }
                            }
                        }

                        if (ListDespFoundPallet.Count > 0)
                        {
                            CurrentOdh.ListPallet_LoadedOutOnOtherOrder = ListDespFoundPallet;
                        }
                    }
                    rtnVal = stockmove_dw.IsSuccess;
                }
                #endregion

                #region Pallets on other orders
                if (rtnVal && ListOwnPallet_TRLoad.Count > 0)
                {
                    Result<List<STOCK_MOVE_DW>> stockmove_dw = null;

                    stockmove_dw = await Paperless_DB.STOCK_MOVE_DW_ListTRLOADByListPalNo(ListOwnPallet_TRLoad);

                    if (stockmove_dw.IsSuccess && stockmove_dw.Value.Count > 0)
                    {
                        // We have records.. see if any TR.LOAD is for another order
                        foreach (STOCK_MOVE_DW sm in stockmove_dw.Value)
                        {
                            if (sm.MOVE_TYPE == "TR.LOAD" && sm.SITE_NO == Site)
                            {
                                // Remove # from string - if no # this returns the whole string anyway
                                string match_invno = sm.INV_NO.Split('#', 2)[0];

                                if (match_invno != pickhead_dw.Value[0].PHEAD_ID)
                                {
                                    // Different Order
                                    if (!ListOwnFoundPallet.Contains(sm.PAL_NO))
                                        ListOwnFoundPallet.Add(sm.PAL_NO);
                                }
                            }
                        }

                        if (ListOwnFoundPallet.Count > 0)
                        {
                            CurrentOdh.ListPallet_FromOtherOrder = ListOwnFoundPallet;
                        }
                    }
                    rtnVal = stockmove_dw.IsSuccess;

                }

                #endregion

                return rtnVal;

            }

            Result<List<PICK_DETAIL_DW>> pickdetail_dw = null;
            private async Task<bool> List_PickDetail()
            {

                pickdetail_dw = await Paperless_DB.PICK_DETAIL_DW_ListByKeyIDStartsWith(trigger_record.KEYID);

                if (pickdetail_dw.IsSuccess && CurrentOdh != null)
                    CurrentOdh.ListPickDetailDW = pickdetail_dw.Value;

                return pickdetail_dw.IsSuccess;
            }

            private async Task<bool> List_StockMove()
            {
                Result<List<STOCK_MOVE_DW>> stockmove_dw = null;

                stockmove_dw = await Paperless_DB.STOCK_MOVE_DW_ListByInvNoOrOrdNo(pickhead_dw.Value[0].PHEAD_ID + "#");

                if (stockmove_dw.IsSuccess && CurrentOdh != null)
                    CurrentOdh.ListStockMoveDW = stockmove_dw.Value;

                return stockmove_dw.IsSuccess;
            }

            private async Task<bool> List_Pallet_AtInsert()
            {
                Result<List<WBM_PALLET_DW_ASATINSERT>> pallet_dw_atinserts = null;

                pallet_dw_atinserts = await Paperless_DB.WBM_PALLET_DW_ASASINSERT_ListByListPALNO(CurrentOdh.ListPALNO, Site);

                if (pallet_dw_atinserts.IsSuccess)
                    ListPalletDWAsAtInsert = pallet_dw_atinserts.Value;

                return pallet_dw_atinserts.IsSuccess;
            }

            private async Task<bool> List_Pallet_R()
            {
                Result<List<PALLET_R_DW>> pallet_r_dw = null;

                pallet_r_dw = await Paperless_DB.PALLET_R_ListByListPalNo(CurrentOdh.ListPALNO, Site);

                if (pallet_r_dw.IsSuccess)
                    CurrentOdh.ListPalletR = pallet_r_dw.Value;

                return pallet_r_dw.IsSuccess;
            }



            Result<List<DB_TRANS>> dbTrans = null;
            private async Task<bool> List_DbTrans()
            {

                dbTrans = await Paperless_DB.DB_TRANS_ListByReference(pickhead_dw.Value[0].PHEAD_ID);

                if (dbTrans.IsSuccess && CurrentOdh != null)
                    CurrentOdh.ListDBTrans = dbTrans.Value;

                return dbTrans.IsSuccess;
            }

            private async Task<bool> List_Truck_Load()
            {
                Result<List<TRUCK_LOAD_DW>> truck_load_dw = null;

                truck_load_dw = await Paperless_DB.TRUCK_LOAD_DW_ListByLoad_No(CurrentOdh.PickHeadDW.LOAD_NO);

                if (truck_load_dw.IsSuccess)
                    CurrentOdh.ListTruckLoadDW = truck_load_dw.Value;

                return truck_load_dw.IsSuccess;
            }

            string response;

            private async Task<bool> List_WBM_Stock()
            {
                Stock.Search so = new Stock.Search();
                so.SearchMode = Stock.Search.SearchModeType.Owner_ListProductCode;
                so.ListProductCode = CurrentOdh.ListSKU;
                so.ListOwnerID = new List<int>() { CurrentOwnerID };
                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "StockSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order StockSearch returned no response";
                    logger.Error(failedErrorMessage);
                    return false;
                }
                else
                {
                    try
                    {
                        List<Stock.dbRow> stockList = JsonConvert.DeserializeObject<List<Stock.dbRow>>(response);

                        CurrentOdh.ListStock = stockList;

                        // Check that we have all required stock records
                        if (CurrentOdh.ListSKU.Count() != CurrentOdh.ListSKU.Count())
                        {
                            var missingSKUs = CurrentOdh.ListSKU.Except(CurrentOdh.ListStock.Select(x => x.ProductCode)).ToList();
                            failedErrorMessage = "Order StockSearch missing SKUs: " + string.Join(", ", missingSKUs);
                            logger.Error(failedErrorMessage);
                            return false;
                        }
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order List_WBM_Stock " + ex;
                        logger.Error(failedErrorMessage);
                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_ActionRateCode()
            {
                ActionRateCode.Search so = new ActionRateCode.Search();
                so.ListOwnerID = new List<int> { CurrentOwnerID };
                so.SearchMode = ActionRateCode.Search.SearchModeType.SingleOwner;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "ActionRateCodeSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order ActionRateCode returned no response";
                    logger.Error(failedErrorMessage);
                    return false;
                }
                else
                {
                    try
                    {
                        ListActionRateCode = JsonConvert.DeserializeObject<List<ActionRateCode.dbRow>>(response);
                        ListActionRateCode = ListActionRateCode.OrderBy(arc => arc.OwnerID).ThenBy(arc => arc.SiteID).ToList();
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order List_ActionRateCode " + ex;
                        logger.Error(failedErrorMessage);
                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_CustomerAddressDefault()
            {
                CustomerAddressDefault.Search so = new CustomerAddressDefault.Search();
                so.SearchMode = CustomerAddressDefault.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "CustomerAddressDefaultSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order CustomerAddressDefault returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListCustomerAddressDefault = JsonConvert.DeserializeObject<List<CustomerAddressDefault.dbRow>>(response);

                        ListCustomerAddressDefault = ListCustomerAddressDefault.OrderBy(cad => cad.OwnerID).ThenBy(cad => cad.SiteID).ToList();

                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order ListCustomerAddressDefault " + ex;
                        logger.Error(failedErrorMessage);
                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_PriorityOrder()
            {
                PriorityOrder.Search so = new PriorityOrder.Search();
                so.SearchMode = PriorityOrder.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "PriorityOrderSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order PriorityOrder returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListPriorityOrder = JsonConvert.DeserializeObject<List<PriorityOrder.dbRow>>(response);
                        ListPriorityOrder = ListPriorityOrder.OrderBy(po => po.OwnerID).ThenBy(po => po.SiteID).ToList();
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order ListPriorityOrder " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_ConnoteFee()
            {
                ConnoteFee.Search so = new ConnoteFee.Search();
                so.SearchMode = ConnoteFee.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "ConnoteFeeSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order ConnoteFee returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListConnoteFee = JsonConvert.DeserializeObject<List<ConnoteFee.dbRow>>(response);

                        ListConnoteFee = ListConnoteFee.OrderBy(cf => cf.OwnerID).ThenBy(cf => cf.SiteID).ThenBy(cf => cf.CarrierID).ToList();
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order ListConnoteFee " + ex;
                        logger.Error(failedErrorMessage);
                        return false;
                    }
                }
                return true;
            }

            private int lastRtCllDfnID = 0;
            private async Task<bool> List_RateCollection()
            {
                if (CurrentOwner_dbRow == null)
                    return false;
                RateCollection.Search so = new RateCollection.Search();
                so.SearchMode = RateCollection.Search.SearchModeType.SingleRateCollectionDefnID;
                so.ListRateCollectionDefnID = new List<int> { CurrentOwner_dbRow.CurrentRateCollectionDefnID };

                // Check for a change in RateCollectionDefnID based on dates.

                if (pickhead_dw.Value[0].DEL_DATE != null && CurrentOwner_dbRow.DateOfChange != null && pickhead_dw.Value[0].DEL_DATE > CurrentOwner_dbRow.DateOfChange)
                    so.ListRateCollectionDefnID = new List<int> { CurrentOwner_dbRow.NewRateCollectionDefnID };

                // If the colection we already have are the same no need to fetch again

                if (lastRtCllDfnID == so.ListRateCollectionDefnID[0])
                    return true;
                if (oneValue && ListRateCollection != null && ListRateCollection.Count() > 0)
                {
                    ListRateCollection = ListRateCollection.Where(x => x.RateCollectionDefnID == so.ListRateCollectionDefnID[0]).ToList();
                    return true;
                }

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "RateCollectionSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order RateCollection returned no response";
                    logger.Error(failedErrorMessage);
                    return false;
                }
                else
                {
                    try
                    {
                        ListRateCollection = JsonConvert.DeserializeObject<List<RateCollection.dbRow>>(response);
                        lastRtCllDfnID = so.ListRateCollectionDefnID[0];
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order List_RateCollection " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_RateCode()
            {
                RateCode.Search so = new RateCode.Search();
                so.SearchMode = RateCode.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "RateCodeSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order RateCode returned no response";
                    logger.Error(failedErrorMessage);
                    return false;
                }
                else
                {
                    try
                    {
                        ListRateCode = JsonConvert.DeserializeObject<List<RateCode.dbRow>>(response);
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order List_RateCode " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_TableRate()
            {
                TableRate.Search so = new TableRate.Search();
                so.SearchMode = TableRate.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "TableRateSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order TableRate returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListTableRate = JsonConvert.DeserializeObject<List<TableRate.dbRow>>(response);
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order List_TableRate " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> HasNoTransactionXref()
            {
                PaperlessTransactionXref.dbRow PaperlessTransactionXrefRow = null;
                PaperlessTransactionXref.Search so = new PaperlessTransactionXref.Search();
                so.SearchMode = PaperlessTransactionXref.Search.SearchModeType.PaperlessKeyID;
                so.PaperlessKeyID = pickhead_dw.Value[0].PHEAD_ID;
                if (so.PaperlessKeyID.Length > 5)
                    so.PaperlessKeyID = so.PaperlessKeyID.Substring(5, so.PaperlessKeyID.Length - 5);

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "PaperlessTransactionXrefSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order PaperlessTrasactionXref returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        List<PaperlessTransactionXref.dbRow> ListPaperlessTransactionXref = JsonConvert.DeserializeObject<List<PaperlessTransactionXref.dbRow>>(response);

                        if (ListPaperlessTransactionXref != null && ListPaperlessTransactionXref.Count > 0)
                        {
                            failedErrorMessage = "Already has a transaction";
                            return false;
                        }
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order Get_PaperlessTransactionXref " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> Get_ZoneProcessing()
            {
                ZoneProcessing.dbRow ZoneProcessingRow = null;
                string zkey = CurrentSiteID + "-" + CurrentOdh.PickHeadDW.OUT_ZONE;
                if (DictZoneProcessing.TryGetValue(zkey, out ZoneProcessingRow))
                {
                    CurrentOdh.ZoneProcessing = ZoneProcessingRow;
                    return true;
                }
                else
                {
                    ZoneProcessing.Search so = new ZoneProcessing.Search();
                    so.SearchMode = ZoneProcessing.Search.SearchModeType.SiteZoneNumber;
                    so.ZoneNumber = CurrentOdh.PickHeadDW.OUT_ZONE;
                    so.ListSiteID = new List<int>() { CurrentSiteID };

                    string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                    response = CAPI.FetchFromAPIWithKeyID(jsonString, "ZoneProcessingSearch");
                    if (response == null)
                    {
                        failedErrorMessage = "Order ZoneProcessing returned no response";
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                    else
                    {
                        try
                        {
                            List<ZoneProcessing.dbRow> ListZoneProcessing = JsonConvert.DeserializeObject<List<ZoneProcessing.dbRow>>(response);

                            if (ListZoneProcessing != null && ListZoneProcessing.Count > 0)
                            {
                                CurrentOdh.ZoneProcessing = ListZoneProcessing[0];
                                DictZoneProcessing.Add(zkey, ListZoneProcessing[0]);
                            }
                        }
                        catch (Exception ex)
                        {
                            failedErrorMessage = "Order Get_ZoneProcessing " + ex;
                            logger.Error(failedErrorMessage);

                            return false;
                        }
                    }
                    return true;
                }
            }

            private async Task<bool> Get_CustomerAddress()
            {
                // Check if we have a valid non null customernumber. Only trim if not null.

                CurrentCustomerAddressCustomerNumber = CurrentOdh.PickHeadDW.CUST_NO;
                if (CurrentCustomerAddressCustomerNumber != null)
                {
                    CurrentCustomerAddressCustomerNumber = CurrentCustomerAddressCustomerNumber.Trim();
                }

                if (string.IsNullOrEmpty(CurrentCustomerAddressCustomerNumber))
                {
                    CurrentCustomerAddressCustomerNumber = null;
                    return true;
                }
                else
                {
                    CustomerAddress.Search so = new CustomerAddress.Search();
                    so.SearchMode = CustomerAddress.Search.SearchModeType.OwnerCustomerID;
                    so.ListOwnerID = new List<int>() { CurrentOwnerID };
                    so.CustomerID = CurrentOdh.PickHeadDW.CUST_NO;

                    string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                    response = CAPI.FetchFromAPIWithKeyID(jsonString, "CustomerAddressSearch");
                    if (response == null)
                    {
                        failedErrorMessage = "Order CustomerAddress returned no response";
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                    else
                    {
                        try
                        {
                            List<CustomerAddress.dbRow> ListCustomerAddress = JsonConvert.DeserializeObject<List<CustomerAddress.dbRow>>(response);

                            if (ListCustomerAddress != null && ListCustomerAddress.Count > 0)
                                CurrentOdh.CustomerAddress = ListCustomerAddress[0];
                        }
                        catch (Exception ex)
                        {
                            failedErrorMessage = "Order ListCustomerAddress " + ex;
                            logger.Error(failedErrorMessage);

                            return false;
                        }
                    }
                    return true;
                }
            }

            private bool CreateNewCustomerAddress()
            {
                // this is so it doesn't infinitely trigger
                CustomerAddress CurrentCustAdd = new CustomerAddress();
                CustomerAddress.dbRow dbRow = new CustomerAddress.dbRow();
                dbRow.CompanyID = CurrentCompanyID;
                dbRow.OwnerID = CurrentOwnerID;
                dbRow.SiteID = CurrentSiteID;
                dbRow.Paperless_KeyID = trigger_record.KEYID.Split("_")[0] + "_" + CurrentOdh.PickHeadDW.CUST_NO ?? "";
                dbRow.PalletHireDelayDays = null;
                dbRow.CreatedMethod = "WBM_Or_NCA";
                dbRow.CreatedUserID = GS.selfUserID;
                dbRow.CreatedDateTime = now;
                dbRow.LastAmendedDateTime = now;
                dbRow.LastAmendedMethod = "WBM_Or_NCA";
                dbRow.LastAmendedUserID = GS.selfUserID;
                dbRow.ID = 0;
                dbRow.DeletedFlag = false;
                dbRow.CustomerID = CurrentOdh.PickHeadDW.CUST_NO ?? "";
                dbRow.Name = CurrentOdh.PickHeadDW.CUST_NAME ?? "";
                dbRow.AddressLine1 = CurrentOdh.PickHeadDW.CUST_ST1 ?? "";
                dbRow.AddressLine2 = CurrentOdh.PickHeadDW.CUST_ST2 ?? "";
                dbRow.AddressLine3 = CurrentOdh.PickHeadDW.CUST_ST3 ?? "";
                dbRow.AddressLine4 = "";
                dbRow.Suburb = CurrentOdh.PickHeadDW.CUST_SUB ?? "";
                dbRow.State = CurrentOdh.PickHeadDW.STATE_CODE ?? "";
                dbRow.PostCode = CurrentOdh.PickHeadDW.CUST_PCODE ?? "";
                dbRow.Connote_RateCollectionRateChargeCode = "";
                CurrentCustAdd.dbRow_instance = dbRow;

                ToDo toDo = new ToDo();
                toDo.CalledFrom = GS.selfName;
                toDo.ChangedTime = now;
                ToDo.dbRow tododbrow = new ToDo.dbRow();
                tododbrow.DeletedFlag = false;
                tododbrow.CategoryID = 2;
                tododbrow.ChangeHeaderTableID = 23;
                tododbrow.CompanyID = CurrentCompanyID;
                tododbrow.CreatedDateTime = now;
                tododbrow.CreatedMethod = "WBM_Or_NCA";
                tododbrow.CreatedUserID = GS.selfUserID;
                tododbrow.Description = "New Customer " + (CurrentOdh.PickHeadDW.CUST_NAME ?? "") + " for " + Owner;
                tododbrow.EventDateTime = now;
                tododbrow.LastAmendedDateTime = now;
                tododbrow.LastAmendedMethod = "WBM_Or_NCA";// all these rows have limited characters so truncate where you can
                tododbrow.LastAmendedUserID = GS.selfUserID;
                tododbrow.Note = "Created From details on an Order, please check fields";
                tododbrow.OwnerID = CurrentOwnerID;
                tododbrow.SiteID = CurrentSiteID;
                tododbrow.SourceID = 0;
                tododbrow.StatusID = 0;
                toDo.dbRow_instance = tododbrow;
                CurrentCustAdd.ToDo = toDo;

                CurrentCustAdd.CalledFrom = GS.selfName;
                CurrentCustAdd.ChangedTime = now;

                return CAPI.SaveToAPI(CurrentCustAdd, "/api/CustomerAddressSave");
            }

            private int lastPrDfnID = 0;
            private async Task<bool> List_ProcessingRule()
            {
                if (CurrentOwner_dbRow == null)
                    return false;
                ProcessingRule.Search so = new ProcessingRule.Search();
                so.SearchMode = ProcessingRule.Search.SearchModeType.ProcessingRuleDefnID;
                so.ProcessingRuleDefnID = CurrentOwner_dbRow.CurrentProcessingRuleDefnID;
                if (pickhead_dw.Value[0].DEL_DATE != null && CurrentOwner_dbRow.DateOfChange != null && pickhead_dw.Value[0].DEL_DATE > CurrentOwner_dbRow.DateOfChange)
                    so.ProcessingRuleDefnID = CurrentOwner_dbRow.NewProcessingRuleDefnID;
                if (lastPrDfnID == so.ProcessingRuleDefnID)
                    return true;
                if (oneValue && ListProcessingRule != null && ListProcessingRule.Count() > 0)
                {
                    ListProcessingRule = ListProcessingRule.Where(x => x.ProcessingRuleDefnID == so.ProcessingRuleDefnID && x.ProcessCategoryID == 3).OrderBy(pr => pr.SortOrder).ToList();
                    return true;
                }
                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "ProcessingRuleSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order ProcessingRuleSearch returned no response";
                    logger.Error("Order ProcessingRuleSearch returned no response");
                    return false;
                }
                else
                {
                    try
                    {
                        ListProcessingRule = JsonConvert.DeserializeObject<List<ProcessingRule.dbRow>>(response);

                        // Only want paperless order process
                        ListProcessingRule = ListProcessingRule.Where(pr => pr.ProcessCategoryID == 3).OrderBy(pr => pr.SortOrder).ToList();
                        lastPrDfnID = so.ProcessingRuleDefnID;
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order List_ProcessingRule " + ex;
                        logger.Error("Order List_ProcessingRule " + ex);
                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_Carrier()
            {
                Carrier.Search so = new Carrier.Search();
                so.SearchMode = Carrier.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "CarrierSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order Carrier returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListCarrier = JsonConvert.DeserializeObject<List<Carrier.dbRow>>(response);
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order ListCarrier " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_CustomOptions()
            {
                CustomOptions.Search so = new CustomOptions.Search();
                so.SearchMode = CustomOptions.Search.SearchModeType.AllNoExtended;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "CustomOptionsSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order CustomOptions returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListCustomOptions = JsonConvert.DeserializeObject<List<CustomOptions.dbRow>>(response);
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order ListCustomOptions " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> List_RateFunction()
            {
                RateFunction.Search so = new RateFunction.Search();
                so.SearchMode = RateFunction.Search.SearchModeType.AllRecords;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "RateFunctionSearch");
                if (response == null)
                {
                    failedErrorMessage = "Order RateFunction returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        ListRateFunction = JsonConvert.DeserializeObject<List<RateFunction.dbRow>>(response);

                        foreach (RateFunction.dbRow rfRow in ListRateFunction)
                        {
                            if (!DictRateFunctionSortOrder.ContainsKey(rfRow.ID))
                                DictRateFunctionSortOrder.Add(rfRow.ID, rfRow.SortOrder);
                        }

                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order ListRateFunction " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private async Task<bool> Cost_Order()
            {
                Transaction_Costing tc = new Transaction_Costing();
                tc.thRow = CurrentOdh.TransactionHolder.TransactionHeader_Row;
                tc.ListTransactionDetail_Costing = new List<Transaction_Costing.TransactionDetail_Costing>();

                Transaction_Costing.TransactionDetail_Costing tdc;
                foreach (TransactionDetail.dbRow td in CurrentOdh.TransactionHolder.ListTransactionDetail)
                {
                    tdc = new Transaction_Costing.TransactionDetail_Costing();
                    tdc.tdRow = td;
                    tc.ListTransactionDetail_Costing.Add(tdc);
                }

                Transaction_CostingHolder sendtch = new Transaction_CostingHolder(tc);
                Transaction_CostingHolder returntch = null;

                string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(sendtch);

                response = CAPI.FetchFromAPIWithKeyID(jsonString, "TransactionCostingCost");
                if (response == null)
                {
                    failedErrorMessage = "Order TransactionCostingCost returned no response";
                    logger.Error(failedErrorMessage);

                    return false;
                }
                else
                {
                    try
                    {
                        returntch = JsonConvert.DeserializeObject<Transaction_CostingHolder>(response);
                    }
                    catch (Exception ex)
                    {
                        failedErrorMessage = "Order TransactionCostingCost deserialise " + ex;
                        logger.Error(failedErrorMessage);

                        return false;
                    }

                    // only here if successful deserialise
                    if (returntch.CostedOK == true)
                    {
                        if (returntch.ListTransactionCosting[0].CostedOK == false)
                        {
                            failedErrorMessage = "Order TransactionCostingCost returned CostedOK = false";
                            logger.Error(failedErrorMessage);

                            return false;
                        }
                        else
                        {
                            ProcessReturnCosting(returntch.ListTransactionCosting[0]);
                        }
                    }
                    else
                    {
                        failedErrorMessage = "Order TransactionCostingCost returned no costing records";
                        logger.Error(failedErrorMessage);

                        return false;
                    }
                }
                return true;
            }

            private void ProcessReturnCosting(wbm_common.NonDatabaseObjects.Transaction_Costing tc)
            {
                CurrentOdh.TransactionHolder.TransactionHeader_Row = tc.thRow;
                CurrentOdh.TransactionHolder.ListTransactionDetail.Clear();
                foreach (Transaction_Costing.TransactionDetail_Costing tdc in tc.ListTransactionDetail_Costing)
                {
                    TransactionDetail.dbRow td = tdc.tdRow;
                    CurrentOdh.TransactionHolder.ListTransactionDetail.Add(td);
                }
                CurrentOdh.TransactionHolder.TransactionHeader_Row.InvoiceExGST = CurrentOdh.TransactionHolder.TransactionHeader_Row.InvoiceExFuel + CurrentOdh.TransactionHolder.TransactionHeader_Row.InvoiceFuel;
            }

            private bool SaveFunction()
            {
                ListTrans.Add(new WBM_BackgroundProcessor.Models.Excel.TransExcel.Trans(CurrentOdh.TransactionHolder.TransactionHeader_Row, CurrentOdh.TransactionHolder.ListTransactionDetail, CurrentOdh.TransactionHolder.ListTransactionException, pickhead_dw.Value[0].KEYID));
                OrderCount++;

                try
                {
                    //SaveAPIFunctionCall();
                }
                catch (Exception ex)
                {
                    logger.Error("Order SaveFunction " + ex);
                    return false;
                }

                return true;
            }

            private bool DoTranslations()
            {
                // No trans
                return true;
            }

            private async Task<bool> ReadRecord()
            {
                pickhead_dw = await ReadPickHeadFromDB();
                if (pickhead_dw.IsSuccess && pickhead_dw.Value.Count() == 0)
                {
                    CanDeleteTriggerRecord = true;
                    return false;
                }
                if (!await List_PickDetail())
                    return false;

                if (!await List_StockMove())
                    return false;

                if (!await List_DbTrans())
                    return false;

                return pickhead_dw.IsSuccess && pickhead_dw.Value.Count() > 0;
            }

            private void SaveAPIFunctionCall()
            {
                CurrentOdh.TransactionHolder.CalledFrom = GS.selfName;
                CurrentOdh.TransactionHolder.ChangedTime = now;

                //   if (CAPI.SaveToAPI(CurrentOdh.TransactionHolder, "/api/TransactionHolderSave"))
                //       CanDeleteTriggerRecord = true;
                //   else
                //       CanDeleteTriggerRecord = false; // error 
            }

            private bool ReadFromAPI()
            {
                return true;
            }

            private async Task<Result<List<PICK_HEAD_DW>>> ReadPickHeadFromDB()
            {
                return await Paperless_DB.PICK_HEAD_DW_ListByKeyID(trigger_record.KEYID);
            }

            private Boolean IsOrderReadyToProcess()
            {
                // check if order is in a status that should be processed, or if we need to wait for more updates to come in before processing
                if (pickhead_dw.Value[0].PHEAD_STATUS == "10")
                    return true;
                failedErrorMessage = "PHEAD_STATUS = " + (pickhead_dw.Value[0].PHEAD_STATUS == "" ? "<empty string>" : pickhead_dw.Value[0].PHEAD_STATUS);
                return false;
            }

            private void SetOwnerFlags_ForODH()
            {
                if (CurrentOwnerID != CustomOptionsCurrentOwnerID)
                {
                    ListCustomOptionsForOwner = ListCustomOptions.Where(r => r.OwnerID == CurrentOwnerID || r.OwnerID == 0).ToList();
                    CustomOptionsCurrentOwnerID = CurrentOwnerID;
                }

                CurrentOdh.ListCustomOptions = ListCustomOptionsForOwner;
            }

            private Boolean CanProcess()
            {
                // First part of KEYID is the site; need to see if the site is enabled before proceeding further
                String[] keyid_parts = trigger_record.KEYID.Split('_');
                if (keyid_parts.Length > 0) // we can combine these but also could just show when key or owner is missing
                {
                    if (keyid_parts.Length > 1 && keyid_parts[1].Length >= 5)
                    {
                        Site = keyid_parts[0];
                        Owner = keyid_parts[1].Substring(0, 5);
                        wbm_api.FieldState OwnerFS = wbm_api.FieldState.NotFound;
                        wbm_api.FieldState SiteFS = wbm_api.FieldState.NotFound;
                        if (Owner == PreviousOwner && Site == PreviousSiteName)
                        {
                            // Results for this site will be same as previous, re-use
                            CanDeleteTriggerRecord = PreviousCanDeleteTriggerRecord;
                            return PreviousCanProcessTriggerRecord;
                        }
                        else if (Owner == PreviousOwner)
                        {
                            // if the previous loop had the same owner we don't look up again
                            OwnerFS = previousOwnerFS;
                            SiteFS = FindSiteFS();
                            previousSiteFS = SiteFS;
                        }
                        else if (Site == PreviousSiteName)
                        {
                            // if the previous loop had the same site we don't look up again
                            SiteFS = previousSiteFS;
                            OwnerFS = FindOwnerFS();
                            previousOwnerFS = OwnerFS;
                        }
                        else
                        {
                            SiteFS = FindSiteFS();
                            previousSiteFS = SiteFS;
                            OwnerFS = FindOwnerFS();
                            previousOwnerFS = OwnerFS;
                        }


                        if (SiteFS == wbm_api.FieldState.NotFound || OwnerFS == wbm_api.FieldState.NotFound)
                        {
                            // don't delete, don't process
                            PreviousCanDeleteTriggerRecord = false;
                            PreviousCanProcessTriggerRecord = false;
                            if (SiteFS == wbm_api.FieldState.NotFound && OwnerFS == wbm_api.FieldState.NotFound)
                                EmailHelper.SendEmail(trigger_record.KEYID, Owner + ", " + Site, EmailHelper.IssueType.Multiple, "Order");
                            else if (SiteFS == wbm_api.FieldState.NotFound)
                                EmailHelper.SendEmail(trigger_record.KEYID, Site, EmailHelper.IssueType.Site, "Order");
                            else if (OwnerFS == wbm_api.FieldState.NotFound)
                                EmailHelper.SendEmail(trigger_record.KEYID, Owner, EmailHelper.IssueType.Owner, "Order");

                            failedErrorMessage = "site or owner not found";
                            return false;
                        }
                        else if (SiteFS == wbm_api.FieldState.Inactive || OwnerFS == wbm_api.FieldState.Inactive)
                        {
                            // both exist, one or more is inactive, delete and don't process
                            CanDeleteTriggerRecord = true;
                            PreviousCanDeleteTriggerRecord = true;
                            PreviousCanProcessTriggerRecord = false;
                            failedErrorMessage = "site or owner is inactive";
                            return false;
                        }
                        else
                        {
                            // both exist and are active, proceed to process, but whether it can be deleted gets deteremined later on
                            PreviousCanDeleteTriggerRecord = false;
                            PreviousCanProcessTriggerRecord = true;
                            return true;
                        }
                    }
                }
                else
                    EmailHelper.SendEmail(trigger_record.KEYID, "", EmailHelper.IssueType.Format, "Order");

                failedErrorMessage = "CanProcess failed to end of routine";
                return false;
            }

            private wbm_api.FieldState previousSiteFS = wbm_api.FieldState.NotFound;
            private wbm_api.FieldState previousOwnerFS = wbm_api.FieldState.NotFound;


            private wbm_api.FieldState FindOwnerFS()
            {
                PreviousOwner = Owner;
                if (!oneValue)
                    LoadOwnerDataRequired = true;
                CurrentOwnerID = wbm_api.GetOwnerID(Owner);
                if (CurrentOwnerID == 0) // site doesn't exist
                    return wbm_api.FieldState.NotFound;
                else if (!wbm_api.IsOwnerActive(CurrentOwnerID)) // non 0 owner id
                    return wbm_api.FieldState.Inactive;
                return wbm_api.FieldState.Active;
            }

            private wbm_api.FieldState FindSiteFS()
            {
                PreviousSiteName = Site;
                (int, int) SiteIDCompanyID = wbm_api.GetSiteNumberCompanyID(Site);
                if (SiteIDCompanyID == (0, 0)) // site doesn't exist
                    return wbm_api.FieldState.NotFound;
                CurrentSiteID = SiteIDCompanyID.Item1;
                CurrentCompanyID = SiteIDCompanyID.Item2;
                if (CurrentSiteID != 0 && !wbm_api.IsSiteActive(CurrentSiteID))
                    return wbm_api.FieldState.Inactive;
                return wbm_api.FieldState.Active;
            }




            public async Task ProduceExcel()
            {

                // First cost these jobs

                tempCosting tc = new tempCosting();
                tc.ListTableRate = ListTableRate;
                tc.ListRateCollection = ListRateCollection;
                tc.ListRateCode = ListRateCode;
                tc.ProcessListTrans(ref ListTrans);

                if (excelReport == null)
                    excelReport = new TransExcel();

                excelReport.ListTrans = ListTrans;
                if (ValuesFromExcel != null)
                    excelReport.ExcelValues = ValuesFromExcel;
                else
                    excelReport.ExcelValues = new Dictionary<string, List<EERow>>();

                excelReport.ValuesThatDidntComplete = OrdersThatDidntComplete;

                await excelReport.GenerateExcel();

                WBM_BackgroundProcessor.Helpers.general.debugWriteFile(excelReport.ms, "OrderExcel");
            }
        }
    }
}

    
