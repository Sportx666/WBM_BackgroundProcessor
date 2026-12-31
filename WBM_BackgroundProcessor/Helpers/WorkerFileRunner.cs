using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WBM_BackgroundProcessor.Models.Excel;
using WBM_BackgroundProcessor.Models.Paperless_DB;
using WBM_BackgroundProcessor.Paperless_DB;
using WBM_BackgroundProcessor.Polling.PaperlessPolling;
using wbm_common.DataObjects;

namespace WBM_BackgroundProcessor.Helpers
{
    public class WorkerFileRunner
    {
        public WorkerFileRunner() { }
        public async Task<bool> Run(PaperlessDatabase db_Paperless)
        {
            WBM_BackgroundProcessor.Polling.PaperlessPolling.order.Poll poll_order = new WBM_BackgroundProcessor.Polling.PaperlessPolling.order.Poll(db_Paperless);
            WBM_BackgroundProcessor.Polling.PaperlessPolling.receipt.Poll poll_receipt = new WBM_BackgroundProcessor.Polling.PaperlessPolling.receipt.Poll(db_Paperless);
            List<List<string>> csvTableOrdersAndReceipts = CsvExtraction.ReadDataFromCSV();
            tempCosting tc = new tempCosting();
            int i = 0;
            List<WBM_BackgroundProcessor.Models.Excel.TransExcel.Trans> AllListTrans = new List<TransExcel.Trans>();
            bool rtnVal = true;
            if (!await List_ActionRateCode())
                rtnVal = false;

            if (!await List_ZoneProcessing())
                rtnVal = false;

            if (!await List_StockRateCategory())
                rtnVal = false;

            if (!await List_DevanLookup())
                rtnVal = false;

            if (!await List_ContainerHeavyLift())
                rtnVal = false;

            if (!await List_ContainerLift())
                rtnVal = false;

            if (!await List_RateCode())
                rtnVal = false;

            if (!await List_TableRate())
                rtnVal = false;

            if (!await List_RateCollection())
                rtnVal = false;

            if (!await List_ContainerUnLoadType())
                rtnVal = false;

            if (!await List_CustomOptions())
                rtnVal = false;

            if (!await List_ProcessingRule())
                rtnVal = false;
            if (!rtnVal)
                return false;

            List<string> toSkipOrder = new List<string>();
            List<string> toSkipReceipt = new List<string>();
            bool skipping = true;
            while (i < csvTableOrdersAndReceipts.Count)
            {
                if (csvTableOrdersAndReceipts[i][8] == null || csvTableOrdersAndReceipts[i][2] == null
                    || csvTableOrdersAndReceipts[i][2].Contains("HIRE") || csvTableOrdersAndReceipts[i][2].Contains("STORAGE")
                     || csvTableOrdersAndReceipts[i][2].Contains("PAL.BARR") || csvTableOrdersAndReceipts[i][2].Contains("PAL.CAP"))
                {
                    i++;
                    continue;
                }
                string reference = csvTableOrdersAndReceipts[i][8].ToString();
                //if (!new List<string> { "SO-4680615" }.Contains(reference))
                {
                    //i++;
                    //continue;
                }
                List<List<string>> minorTable = new List<List<string>>();
                minorTable.Add(csvTableOrdersAndReceipts[i]);
                while (i < csvTableOrdersAndReceipts.Count - 1 && reference == csvTableOrdersAndReceipts[i + 1][8])
                {
                    i++;
                    minorTable.Add(csvTableOrdersAndReceipts[i]);
                }
                if (minorTable.Any(x => (x[9] != null && x[9].Contains("10"))
                || (x[2] != null && x[2].Contains("DESP.MERGE"))))
                {
                    poll_order = new WBM_BackgroundProcessor.Polling.PaperlessPolling.order.Poll(db_Paperless);
                    poll_order.trigger_record = new TRIGGER_PICK_HEAD_DW { KEYID = reference };
                    poll_order.ListCustomOptions = ListCustomOptions;
                    poll_order.ListRateCode = ListRateCode;
                    poll_order.ListActionRateCode = ListActionRateCode;
                    poll_order.ListTableRate = ListTableRate;
                    poll_order.ListRateCollection = ListRateCollection;
                    poll_order.ListProcessingRule = ListProcessingRule;
                    poll_order.LoadOwnerDataRequired = false;
                    poll_order.CAPI = CAPI;
                    poll_order.toSkip = toSkipOrder;
                    await poll_order.PollTriggerTable(order.Poll.OrderEnum.OneValue);
                    toSkipOrder = poll_order.toSkip;
                    if (!poll_order.pickhead_dw.IsSuccess || poll_order.pickhead_dw.Value.Count() == 0)
                        minorTable[0][20] = "Unable To Read";
                    else if (poll_order.OrdersThatDidntComplete.Count > 0)
                    {
                        if (poll_order.OrdersThatDidntComplete[0].Item2.Contains("returned no response"))
                            minorTable[0][20] = "API missing data";
                        else if (poll_order.OrdersThatDidntComplete[0].Item2.Contains("site or ownder"))
                            minorTable[0][20] = "site or owner problem";
                        //else if (poll_order.OrdersThatDidntComplete[0].Item2.Contains("Order not ready"))
                        //    minorTable[0][20] = "Not Ready";
                        else if (poll_order.OrdersThatDidntComplete[0].Item2.Contains("Already has a transaction"))
                            minorTable[0][20] = "Already has a transaction";
                        else if (poll_order.OrdersThatDidntComplete[0].Item2.Contains("Order database rows failed to read from API"))
                            minorTable[0][20] = "Couldn't read database rows from API";
                        else if (poll_order.OrdersThatDidntComplete[0].Item2.Contains("TransactionCostingCost"))
                            minorTable[0][20] = "TransactionCostingCost";
                        else
                            minorTable[0][20] = poll_order.OrdersThatDidntComplete[0].Item2;
                    }
                    else
                    {
                        minorTable[0][20] = "Success";
                        if (poll_order.ListTrans.Count() > 0)
                        AllListTrans.Add(poll_order.ListTrans[0]);
                    }
                }
                else
                {
                    poll_receipt = new WBM_BackgroundProcessor.Polling.PaperlessPolling.receipt.Poll(db_Paperless);
                    poll_receipt.UnCutID = reference;
                    poll_receipt.ListCustomOptions = ListCustomOptions;
                    poll_receipt.ListRateCode = ListRateCode;
                    poll_receipt.ListActionRateCode = ListActionRateCode;
                    poll_receipt.ListZoneProcessing = ListZoneProcessing;
                    poll_receipt.ListStockRateCategory = ListStockRateCategory;
                    poll_receipt.ListDevanLookup = ListDevanLookup;
                    poll_receipt.ListContainerLift = ListContainerLift;
                    poll_receipt.ListContainerHeavyLift = ListContainerHeavyLift;
                    poll_receipt.ListContainerUnLoadType = ListContainerUnLoadType;
                    poll_receipt.ListRateCollection = ListRateCollection;
                    poll_receipt.ListProcessingRule = ListProcessingRule;
                    poll_receipt.LoadOwnerDataRequired = false;
                    poll_receipt.CAPI = CAPI;
                    poll_receipt.toSkip = toSkipReceipt;
                    await poll_receipt.PollTriggerTable(receipt.Poll.ReceiptEnum.OneValue);
                    toSkipReceipt = poll_receipt.toSkip;
                    if (!poll_receipt.purchOrd_dw.IsSuccess || poll_receipt.purchOrd_dw.Value.Count() == 0 || !poll_receipt.purchOrd_dw.Value[0].KEYID.Contains("_"))
                        minorTable[0][20] = "Unable To Read";
                    else if (poll_receipt.ReceiptsThatDidntComplete.Count > 0)
                    {
                        if (poll_receipt.ReceiptsThatDidntComplete[0].Item2.Contains("returned no response"))
                            minorTable[0][20] = "API missing data";
                        else if (poll_receipt.ReceiptsThatDidntComplete[0].Item2.Contains("site or owner"))
                            minorTable[0][20] = "site or owner problem";
                        //else if (poll_receipt.ReceiptsThatDidntComplete[0].Item2.Contains("CheckPutawayPass failed"))
                        //    minorTable[0][20] = "Not Ready";
                        else if (poll_receipt.ReceiptsThatDidntComplete[0].Item2.Contains("Already has a transaction"))
                            minorTable[0][20] = "Already has a transaction";
                        else if (poll_receipt.ReceiptsThatDidntComplete[0].Item2.Contains("Couldn't read rest of database rows from API"))
                            minorTable[0][20] = "Couldn't read database rows from API";
                        else if (poll_receipt.ReceiptsThatDidntComplete[0].Item2.Contains("TransactionCostingCost"))
                            minorTable[0][20] = "TransactionCostingCost";
                        else
                            minorTable[0][20] = poll_receipt.ReceiptsThatDidntComplete[0].Item2;
                    }
                    else
                    {
                        minorTable[0][20] = "Success";
                        if (poll_receipt.ListTrans.Count > 0)
                            AllListTrans.Add(poll_receipt.ListTrans[0]);
                    }
                }
                for (int j = 1; j < minorTable.Count(); j++)
                    minorTable[j][20] = minorTable[0][20];
                i++;
            }
            TransactionListFromCSV TLFCSV = new TransactionListFromCSV();
            tc.ListTableRate = ListTableRate;
            tc.ListRateCollection = ListRateCollection;
            tc.ListRateCode = ListRateCode;
            tc.ProcessListTrans(ref AllListTrans);

            List<TransExcel.Trans> mismatch = AllListTrans.Where(x => Math.Abs(x.header.InvoiceExFuel - x.ListDetail.Sum(y => y.ActualCustomerExtended)) > (decimal)0.02).ToList();
            if (mismatch.Count() > 0)
                mismatch = mismatch;
            TLFCSV.ListTrans = AllListTrans;
            TLFCSV.csvTableOrdersAndReceipts = csvTableOrdersAndReceipts;

            await TLFCSV.GenerateExcel();
            WBM_BackgroundProcessor.Helpers.general.debugWriteFile(TLFCSV.ms, "BigCsvToExcel");
            return true;
        }

        private CommonAPI CAPI = new CommonAPI();
        string response;
        string failedErrorMessage;
        List<CustomerAddressDefault.dbRow> ListCustomerAddressDefault = null;
        List<CustomOptions.dbRow> ListCustomOptions = null;
        List<ActionRateCode.dbRow> ListActionRateCode = null;
        List<ZoneProcessing.dbRow> ListZoneProcessing = null;
        List<ProcessingRule.dbRow> ListProcessingRule = null;
        List<RateCollection.dbRow> ListRateCollection = null;
        List<RateCode.dbRow> ListRateCode = null;
        List<TableRate.dbRow> ListTableRate = null;
        List<DevanLookup.dbRow> ListDevanLookup { get; set; }
        List<ContainerHeavyLift.dbRow> ListContainerHeavyLift { get; set; }
        List<ContainerLift.dbRow> ListContainerLift { get; set; }
        List<StockRateCategory.dbRow> ListStockRateCategory { get; set; }
        List<ContainerUnLoadType.dbRow> ListContainerUnLoadType { get; set; }
        private async Task<bool> List_ActionRateCode()
        {
            ActionRateCode.Search so = new ActionRateCode.Search();
            so.SearchMode = ActionRateCode.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "ActionRateCodeSearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt ActionRateCode returned no response";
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
                    failedErrorMessage = "Receipt ListActionRateCode " + ex;
                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_ZoneProcessing()
        {
            ZoneProcessing.Search so = new ZoneProcessing.Search();
            so.SearchMode = ZoneProcessing.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "ZoneProcessingSearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt ZoneProcessing returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListZoneProcessing = JsonConvert.DeserializeObject<List<ZoneProcessing.dbRow>>(response);
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Receipt ListZoneProcessing " + ex;
                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_StockRateCategory()
        {
            StockRateCategory.Search so = new StockRateCategory.Search();
            so.SearchMode = StockRateCategory.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "StockRateCategorySearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt StockRateCategory returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListStockRateCategory = JsonConvert.DeserializeObject<List<StockRateCategory.dbRow>>(response);
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Receipt ListStockRateCategory " + ex;
                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_DevanLookup()
        {
            DevanLookup.Search so = new DevanLookup.Search();
            so.SearchMode = DevanLookup.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "DevanLookupSearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt DevanLookupSearch returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListDevanLookup = JsonConvert.DeserializeObject<List<DevanLookup.dbRow>>(response);
                    if (ListDevanLookup.Count() == 0)
                        return false;
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Receipt List_DevanLookup" + ex;
                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_ContainerHeavyLift()
        {
            ContainerHeavyLift.Search so = new ContainerHeavyLift.Search();
            so.SearchMode = ContainerHeavyLift.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "ContainerHeavyLiftSearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt ContainerHeavyLiftSearch returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListContainerHeavyLift = JsonConvert.DeserializeObject<List<ContainerHeavyLift.dbRow>>(response);
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Receipt List_ContainerHeavyLift" + ex;
                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_ContainerLift()
        {
            ContainerLift.Search so = new ContainerLift.Search();
            so.SearchMode = ContainerLift.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "ContainerLiftSearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt ContainerLiftSearch returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListContainerLift = JsonConvert.DeserializeObject<List<ContainerLift.dbRow>>(response);
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Receipt List_ContainerLift" + ex;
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
                failedErrorMessage = "Receipt RateCode returned no response";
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
                    failedErrorMessage = "Receipt ListRateCode" + ex;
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
                failedErrorMessage = "Receipt TableRate returned no response";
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
                    failedErrorMessage = "Receipt ListTableRate " + ex;
                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_RateCollection()
        {
            RateCollection.Search so = new RateCollection.Search();
            so.SearchMode = RateCollection.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "RateCollectionSearch");
            if (response == null)
            {
                failedErrorMessage = "Order RateCollection returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListRateCollection = JsonConvert.DeserializeObject<List<RateCollection.dbRow>>(response);
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Order List_RateCollection " + ex;

                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_ContainerUnLoadType()
        {
            ContainerUnLoadType.Search so = new ContainerUnLoadType.Search();
            so.SearchMode = ContainerUnLoadType.Search.SearchModeType.AllRecords;

            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "ContainerUnLoadTypeSearch");
            if (response == null)
            {
                failedErrorMessage = "Receipt ContainerUnLoadTypeSearch returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListContainerUnLoadType = JsonConvert.DeserializeObject<List<ContainerUnLoadType.dbRow>>(response);
                }
                catch (Exception ex)
                {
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

                    return false;
                }
            }
            return true;
        }
        private async Task<bool> List_ProcessingRule()
        {
            ProcessingRule.Search so = new ProcessingRule.Search();
            so.SearchMode = ProcessingRule.Search.SearchModeType.AllRecords;
            string jsonString = Newtonsoft.Json.JsonConvert.SerializeObject(so);

            response = CAPI.FetchFromAPIWithKeyID(jsonString, "ProcessingRuleSearch");
            if (response == null)
            {
                failedErrorMessage = "Order ProcessingRuleSearch returned no response";
                return false;
            }
            else
            {
                try
                {
                    ListProcessingRule = JsonConvert.DeserializeObject<List<ProcessingRule.dbRow>>(response);
                }
                catch (Exception ex)
                {
                    failedErrorMessage = "Order List_ProcessingRule " + ex;
                    return false;
                }
            }
            return true;
        }

    }
}
