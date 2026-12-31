using Microsoft.EntityFrameworkCore.Metadata.Internal;
using NLog;
using NLog.Web;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Reflection.PortableExecutable;
using WBM_BackgroundProcessor.Models.Paperless_DB;
using WBM_BackgroundProcessor.Polling.PaperlessPolling;
using wbm_common.DataObjects;
using static WBM_BackgroundProcessor.Models.Excel.CsvExtraction;
using static WBM_BackgroundProcessor.Models.Excel.ExcelExtraction;
using static WBM_BackgroundProcessor.Models.Excel.TransExcel;

namespace WBM_BackgroundProcessor.Models.Excel
{
    public class TransactionListFromCSV
    {
        private static Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

        public MemoryStream ms;

        public List<Trans> ListTrans = null;

        public string ErrorMessage { get; set; }

        public Boolean HasErrors = false;

        public List<(string, string)> ValuesThatDidntComplete;

        public TransactionListFromCSV()
        {
            ms = new MemoryStream();
        }

        public async Task<bool> GenerateExcel()
        {
            if (await GetData())
            {
                try
                {
                    using (ExcelPackage ep = new ExcelPackage(ms))
                    {
                        WSallRows = ep.Workbook.Worksheets.Add("All rows");
                        allPage();
                        // this happens after all page as it changes in the stored values in our var
                        setupReferences();
                        HireStoragePage(ep, pagetype.Hire);
                        HireStoragePage(ep, pagetype.Storage);
                        allPagePartTwo();
                        ProcessOrdRec(ep, pagetype.Orders);
                        ProcessOrdRec(ep, pagetype.Receipts);
                        ep.Save();
                    }
                }
                catch (Exception excpt)
                {
                    logger.Error("TransactionList GenerateExcel: " + excpt.Message);
                    return false;
                }
            }
            else
                HasErrors = true;

            return !HasErrors;
        }

        Dictionary<int, (pagetype, string, string)> indexToIndicator = new Dictionary<int, (pagetype, string, string)>();
        Dictionary<int, int> remapIndexForSumming = new Dictionary<int, int>();
        List<int> firstindex = new System.Collections.Generic.List<int>();
        private void setupReferences()
        {
            Dictionary<string, List<int>> referenceToindices = new Dictionary<string, List<int>>();
            for (int i = 0; i < csvTableOrdersAndReceipts.Count; i++)
            {
                string reference = csvTableOrdersAndReceipts[i][8];
                string action = csvTableOrdersAndReceipts[i][2];
                if ((action != null && fromdataclasscsv.TryGetValue(action, out List<DataClass> dcout) && dcout.Any(y => y.Category == "Storage"))
                    || (csvTableOrdersAndReceipts[i][1] != null && csvTableOrdersAndReceipts[i][1].Split()[0] == "STORAGE"))
                {
                    indexToIndicator.Add(i, (pagetype.Storage, "Storage", reference));
                    continue;
                }
                if (action != null && fromdataclasscsv.TryGetValue(action, out List<DataClass> dcouttwo) && dcouttwo.Any(y => y.Category == "Hire"))
                {
                    indexToIndicator.Add(i, (pagetype.Hire, "Hire", reference));
                    continue;
                }
                if (reference == null || (action != null && (action == "PAL.BARR" || action == "PAL.CAP")))
                {
                    indexToIndicator.Add(i, (pagetype.None, "Skip", reference));
                    continue;
                }
                if (referenceToindices.TryGetValue(reference, out List<int> tmplst))
                {
                    // reference already matches here so just check action
                    int found = tmplst.FirstOrDefault(x => csvTableOrdersAndReceipts[x][2] == csvTableOrdersAndReceipts[i][2]);
                    if (found == 0)
                    {
                        tmplst.Add(i);
                        referenceToindices[reference] = tmplst;
                    }
                    else
                    {
                        // same charge so sum for later
                        csvTableOrdersAndReceipts[found][6] = (int.Parse(csvTableOrdersAndReceipts[found][6]) + int.Parse(csvTableOrdersAndReceipts[i][6])).ToString();
                        csvTableOrdersAndReceipts[found][7] = (decimal.Parse(csvTableOrdersAndReceipts[found][7]) + decimal.Parse(csvTableOrdersAndReceipts[i][7])).ToString();
                        // because we check page type on indexToIndicator and it will only have the summed values this remaps all the ones not on there to on there
                        remapIndexForSumming.Add(i, found);
                    }
                }
                else
                    referenceToindices.Add(reference, new List<int> { i });
            }
            foreach (string reference in referenceToindices.Keys)
            {
                List<string> orderStats = csvTableOrdersAndReceipts.Where((x, cnt) => referenceToindices[reference].Contains(cnt)).Select(x => x[9]).ToList();
                List<string> actions = csvTableOrdersAndReceipts.Where((x, cnt) => referenceToindices[reference].Contains(cnt)).Select(x => x[2]).ToList();
                List<string> results = csvTableOrdersAndReceipts.Where((x, cnt) => referenceToindices[reference].Contains(cnt)).Select(x => x[20]).ToList();
                string result = results.FirstOrDefault(x => x != null);
                if (orderStats.Any(x => x != null && x == "10") || actions.Any(x => x != null && x == "DESP.MERGE")) // order
                    for (int i = 0; i < referenceToindices[reference].Count; i++)
                        indexToIndicator.Add(referenceToindices[reference][i], (pagetype.Orders, result == null ? "Order" : result, reference));
                else
                    for (int i = 0; i < referenceToindices[reference].Count; i++)
                        indexToIndicator.Add(referenceToindices[reference][i], (pagetype.Receipts, result == null ? "Receipt" : result, reference));
                firstindex.Add(referenceToindices[reference][0]);
            }
        }

        // maybe get rid of the result column for this one? doesn't seem to be a use?
        private void HireStoragePage(ExcelPackage ep, pagetype pt)
        {
            switch (pt)
            {
                case pagetype.Hire:
                    WS = ep.Workbook.Worksheets.Add("Hire");
                    break;
                case pagetype.Storage:
                    WS = ep.Workbook.Worksheets.Add("Storage");
                    break;
            }
            commonOrigialHeaders(WS);
            List<int> currentIndices = indexToIndicator.Where(x => x.Value.Item1 == pt).Select(x => x.Key).ToList();
            rc = 4;
            foreach (int i in currentIndices)
            {
                commonOriginalFields(i, WS);
                rc++;
            }
        }

        private void commonOrigialHeaders(ExcelWorksheet myWS)
        {
            myWS.View.FreezePanes(4, 1);
            myWS.Cells[3, 1, 3, 21].Style.Font.Bold = true;
            myWS.Cells[3, 1, 3, 21].Style.Border.Bottom.Style = ExcelBorderStyle.Thick;
            myWS.Column(1).Width = 15;
            myWS.Column(2).Width = 10;
            myWS.Column(3).Width = 15;
            myWS.Column(4).Width = 15;
            myWS.Column(5).Width = 17;
            myWS.Column(5).Style.Numberformat.Format = "dd/mm/yy HH:mm";
            myWS.Column(6).Width = 18;
            myWS.Column(7).Width = 10;
            myWS.Column(8).Width = 10;
            myWS.Column(9).Width = 10;
            myWS.Column(10).Width = 17;
            myWS.Column(11).Width = 20;
            myWS.Column(12).Width = 20;
            myWS.Column(12).Style.Numberformat.Format = "dd/mm/yy HH:mm";
            myWS.Column(13).Width = 30;
            myWS.Column(14).Width = 10;
            myWS.Column(15).Width = 13;

            myWS.Cells[3, 1].Value = "Result";
            myWS.Cells[3, 2].Value = "Owner";
            myWS.Cells[3, 3].Value = "Product/Details";
            myWS.Cells[3, 4].Value = "Action";
            myWS.Cells[3, 5].Value = "T/C";
            myWS.Cells[3, 6].Value = "Date";
            myWS.Cells[3, 7].Value = "Rate";
            myWS.Cells[3, 8].Value = "Quantity";
            myWS.Cells[3, 9].Value = "Amount";
            myWS.Cells[3, 10].Value = "Reference";
            myWS.Cells[3, 11].Value = "Order Status";
            myWS.Cells[3, 12].Value = "Cons No";
            myWS.Cells[3, 13].Value = "Actual Date";
            myWS.Cells[3, 14].Value = "Customer Transfer No";
            myWS.Cells[3, 15].Value = "Customer";
            myWS.Cells[3, 16].Value = "Cust N/O";
            myWS.Cells[3, 17].Value = "Address1";
            myWS.Cells[3, 18].Value = "Address2";
            myWS.Cells[3, 19].Value = "Address3";
            myWS.Cells[3, 20].Value = "Srstate";
            myWS.Cells[3, 21].Value = "Pcode";
        }

        private void commonOriginalFields(int i, ExcelWorksheet myWS)
        {
            // if thi was part of a row that was summed this dictionary finds where it was summed to and uses that row instead
            i = remapIndexForSumming.TryGetValue(i, out int val) ? val : i;
            myWS.Cells[rc, 2].Value = csvTableOrdersAndReceipts[i][0];
            myWS.Cells[rc, 3].Value = csvTableOrdersAndReceipts[i][1];
            myWS.Cells[rc, 4].Value = csvTableOrdersAndReceipts[i][2];
            myWS.Cells[rc, 5].Value = csvTableOrdersAndReceipts[i][3];
            myWS.Cells[rc, 6].Value = csvTableOrdersAndReceipts[i][4];
            myWS.Cells[rc, 7].Value = csvTableOrdersAndReceipts[i][5];
            myWS.Cells[rc, 8].Value = csvTableOrdersAndReceipts[i][6];
            myWS.Cells[rc, 9].Value = csvTableOrdersAndReceipts[i][7];
            myWS.Cells[rc, 10].Value = csvTableOrdersAndReceipts[i][8];
            myWS.Cells[rc, 11].Value = csvTableOrdersAndReceipts[i][9];
            myWS.Cells[rc, 12].Value = csvTableOrdersAndReceipts[i][10];
            myWS.Cells[rc, 13].Value = csvTableOrdersAndReceipts[i][11];
            myWS.Cells[rc, 14].Value = csvTableOrdersAndReceipts[i][12];
            myWS.Cells[rc, 15].Value = csvTableOrdersAndReceipts[i][13];
            myWS.Cells[rc, 16].Value = csvTableOrdersAndReceipts[i][14];
            myWS.Cells[rc, 17].Value = csvTableOrdersAndReceipts[i][15];
            myWS.Cells[rc, 18].Value = csvTableOrdersAndReceipts[i][16];
            myWS.Cells[rc, 19].Value = csvTableOrdersAndReceipts[i][17];
            myWS.Cells[rc, 20].Value = csvTableOrdersAndReceipts[i][18];
            myWS.Cells[rc, 21].Value = csvTableOrdersAndReceipts[i][19];
        }

        private void allPage()
        {
            commonOrigialHeaders(WSallRows);
            int i = 0;
            rc = 4;
            while (i < csvTableOrdersAndReceipts.Count)
            {
                commonOriginalFields(i, WSallRows);
                rc++;
                i++;
            }
        }
        // order order order! not as in orders and receipts but as in order or processing otherwise it won't work :P
        private void allPagePartTwo()
        {
            rc = 4;
            for(int i = 0; i < csvTableOrdersAndReceipts.Count; i++)
            {
                int usei = remapIndexForSumming.TryGetValue(i, out int val) ? val : i;
                switch (indexToIndicator[usei].Item2)
                {
                    case "Hire":
                    case "Storage":
                        break;
                    case "Unable To Read":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.Orange);
                        break;
                    case "Skipped":
                    case "Skip":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.LightSalmon);
                        break;
                    case "Failed":
                    case "Couldn't read database rows from API":
                    case "TransactionCostingCost":
                    default:
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.IndianRed);
                        break;
                    case "Not Ready":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.Azure);
                        break;
                    case "API missing data":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.Yellow);
                        break;
                    case "site or owner problem":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.OrangeRed);
                        break;
                    case "Already has a transaction":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.GreenYellow);
                        break;
                    case "Success":
                        WSallRows.Row(rc).Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        WSallRows.Row(rc).Style.Fill.BackgroundColor.SetColor(Color.LightGreen);
                        break;
                }
                WSallRows.Cells[rc, 1].Value = indexToIndicator[usei].Item2;
                rc++;
            }
        }

        private async Task<bool> GetData()
        {
            fromdataclasscsv = CsvExtraction.Extract();
            return true;
        }

        ExcelWorksheet WS = null;
        ExcelWorksheet WSallRows = null;
        int rc = 4;
        private enum pagetype
        {
            Orders = 0,
            Receipts = 1,
            Hire = 2,
            Storage = 3,
            None = 4
        }

        Dictionary<string, List<DataClass>> fromdataclasscsv;
        public List<List<string>> csvTableOrdersAndReceipts { get; set; }
        // matches up our text and their charges since their names are slightly different
        List<(string, string)> textmismatch = new List<(string, string)> { ("Wrap out pallet", "PALLET REWRAPPING - TRANSPORT"),
        ("EDI Order", "STANDARD ORDER CHARGE"), ("Pick carton", "CARTON PICK"), ("Carton Pick", "CARTON PICK"), ("Outbound label", "DESPATCH LABEL FEE ")
            , ("Invoice Enclosed Envelope", "INVOICE ENCLOSED ENVELOPE")
        , ("Pick full pallet", " FULL PALLET PICK "), ("Full Pallet Pick", "FULL PALLET PICK"), ("Load out full pallet", " TRUCKLOAD FULL PALLET ")
            , ("Outwards Pallet Wrapping", " PALLET REWRAPPING - TRANSPORT "), ("Outwards Labelling", " DESPATCH LABEL FEE ")
            , ("Load out carton", " TRUCKLOAD CARTON "), ("Truckload Pallet", " TRUCKLOAD FULL PALLET "),
        ("Putaway full pallet", " PUT AWAY PALLET "), ("Putaway Carton", " PUT AWAY CARTON "), ("Putaway Pallet", " PUT AWAY PALLET "),
        ("Wrap In Pallet", "INWARDS PALLET WRAPPING"), ("EDI Receipt Return", "RECEIPT PROCESSING FEE"),
        ("Container Lift", "CONTAINER LIFT CHARGE"), ("Devan Loose","CONTAINER UN-LOADING - 40' (L)"),
        ("3rd Pty Connote","3RD PARTY CON NOTE PREPARATION"), ("Priority Order", "PRIORITY ORDER FEE")
        , ("3rd Party Connote", "3RD PARTY CON NOTE PREPARATION"), ("Outwards Pallet Wrapping", "OUTBOUND PALLET WRAP")
            , ("Outwards Labelling", "DESPATCH LABEL CHARGES"), ("EDI Returns Processing", "RECEIPT PROCESSING FEE"), ("Manual Returns Processing", "RETURN ORDER PROCESSING MANUAL")
        , ("Pallet cap Outbound", "PALLET CAP"), ("Pallet cap Inbound", "PALLET CAP"), ("Pallet Iiner Outbound", "PALLET LINER"), ("Manual Receipt", "INWARDS RECEIPT PROCESSING FEE")
        , ("Pallet Layer Pick", "LAYER PICK")};
        List<string> NoQtyCheckNeeded = new List<string> { "Container Lift", "Devan Loose" };
        Boolean FirstHeader = true;

        private void ProcessOrdRec(ExcelPackage ep, pagetype pt)
        {
            try
            {
                switch(pt)
                {
                    case pagetype.Orders:
                        WS = ep.Workbook.Worksheets.Add("Orders");
                        break;
                    case pagetype.Receipts:
                        WS = ep.Workbook.Worksheets.Add("Receipts");
                        break;
                }

                WS.View.FreezePanes(2, 1);
                WS.Cells[1, 1, 1, 19].Style.Font.Bold = true;
                WS.Cells[1, 1, 1, 19].Style.Border.Bottom.Style = ExcelBorderStyle.Thick;
                WS.Column(1).Width = 10;
                WS.Column(2).Width = 10;
                WS.Column(3).Width = 10;
                WS.Column(4).Width = 10;
                WS.Column(5).Width = 17;
                WS.Column(5).Style.Numberformat.Format = "dd/mm/yy HH:mm";
                WS.Column(6).Width = 18;
                WS.Column(7).Width = 20;
                WS.Column(8).Width = 25;
                WS.Column(9).Width = 25;
                WS.Column(10).Width = 17;
                WS.Column(11).Width = 20;
                WS.Column(12).Width = 20;
                WS.Column(13).Width = 30;
                WS.Column(14).Width = 10;
                WS.Column(15).Width = 13;
                //WS.Column(15).Style.Numberformat.Format = "$#,##0.00";

                WS.Column(16).Width = 13;
                WS.Column(17).Width = 13;
                WS.Column(18).Width = 13;
                WS.Column(19).Width = 13;
                //WS.Column(16).Style.Numberformat.Format = "$#,##0.00";

                WS.Cells[1, 1].Value = "Company";
                WS.Cells[1, 2].Value = "Owner";
                WS.Cells[1, 3].Value = "Site";
                WS.Cells[1, 4].Value = "Source";
                WS.Cells[1, 5].Value = "Transaction Date";
                WS.Cells[1, 6].Value = "KEYID";
                WS.Cells[1, 7].Value = "Reference";
                WS.Cells[1, 8].Value = "Description";
                WS.Cells[1, 9].Value = "Debug";
                WS.Cells[1, 10].Value = "Rate Function ID";
                WS.Cells[1, 11].Value = "Rate Code";
                WS.Cells[1, 12].Value = "Charge Description";
                WS.Cells[1, 13].Value = "Full Description";
                WS.Cells[1, 14].Value = "Quantity";
                WS.Cells[1, 15].Value = "Unit Rate";
                WS.Cells[1, 16].Value = "Line Charge";
                WS.Cells[1, 17].Value = "Fuel Levy";
                WS.Cells[1, 18].Value = "Total Charge";
                WS.Cells[1, 19].Value = "Exception";

                /*WS.Column(17).Width = 20;
                WS.Column(18).Width = 35;
                WS.Cells[1, 18].Value = "Descr";
                WS.Cells[1, 19].Value = "SumOfQty";
                WS.Cells[1, 20].Value = "Rate";
                WS.Cells[1, 21].Value = "Amount";*/
                List<int> OneIndexPerReference = indexToIndicator.Where(x => x.Value.Item1 == pt && x.Value.Item2 == "Success" && firstindex.Contains(x.Key)).Select(x => x.Key).ToList();
                rc = 2;

                foreach (int i in OneIndexPerReference)
                {
                    decimal SumTotal = indexToIndicator.Where(x => x.Value.Item3 == csvTableOrdersAndReceipts[i][8]).Sum(x => decimal.Parse(csvTableOrdersAndReceipts[x.Key][7]));
                    //List<(TransactionDetail.dbRow, TransactionHeader.dbRow)> notmatched = new List<(TransactionDetail.dbRow, TransactionHeader.dbRow)>();
                    List<int> csvrowsnotfound = new List<int>();
                    FirstHeader = true;
                    Trans CurrentTrans = ListTrans.FirstOrDefault(x => x.header.TransactionReference.Contains(csvTableOrdersAndReceipts[i][8]));
                    if (CurrentTrans == null)
                        CurrentTrans = ListTrans.FirstOrDefault(x => csvTableOrdersAndReceipts[i][8].Contains(x.header.TransactionReference));
                    if (CurrentTrans != null)
                    {
                        // no charges generated but an error was
                        if (CurrentTrans.ListDetail.Count() == 0 && CurrentTrans.ListException.Count() > 0)
                        {
                            WS.Cells[rc, 1].Value = CurrentTrans.header.CompanyID;
                            WS.Cells[rc, 2].Value = CurrentTrans.header.OwnerID;
                            WS.Cells[rc, 3].Value = CurrentTrans.header.LastAmendedMethod;

                            WS.Cells[rc, 4].Value = CurrentTrans.header.CreatedMethod;
                            WS.Cells[rc, 5].Value = CurrentTrans.header.TransactionDateTime.ToOADate();
                            WS.Cells[rc, 6].Value = CurrentTrans.keyid;
                            WS.Cells[rc, 7].Value = CurrentTrans.header.TransactionReference;
                            WS.Cells[rc, 8].Value = CurrentTrans.header.Description;
                            WS.Cells[rc, 17].Value = CurrentTrans.header.InvoiceExFuel;
                            if (CurrentTrans.ListException != null && CurrentTrans.ListException.Count > 0)
                                WS.Cells[rc, 18].Value = string.Join(", ", CurrentTrans.ListException.Select(x => x.Description));
                            WS.Cells[rc, 9].Value = CurrentTrans.header.LastAmendedMethod;
                            rc++;
                            continue;
                        }
                        foreach (TransactionDetail.dbRow detail in CurrentTrans.ListDetail.Where(x => x.ActualCustomerExtended > 0))
                        {
                            if (fromdataclasscsv.TryGetValue(csvTableOrdersAndReceipts[i][2], out List<DataClass> output))
                            {
                                DataClass match = output.FirstOrDefault(x => textmismatch.Any(y => y.Item2.Trim() == x.DESCRIPTION.Trim() && detail.FullDescription.ToUpper() == y.Item1.Trim().ToUpper()));
                                if (match != null)
                                {
                                    printCommonValues(CurrentTrans.header, detail, WS, SumTotal, CurrentTrans.keyid, CurrentTrans.ListException);
                                    /*WS.Cells[rc, 17].Value = "MATCH:";
                                    WS.Cells[rc, 18].Value = match.DESCRIPTION;
                                    WS.Cells[rc, 19].Value = decimal.Parse(csvTableOrdersAndReceipts[i][6]).ToString("0");
                                    WS.Cells[rc, 20].Value = decimal.Parse(csvTableOrdersAndReceipts[i][5]).ToString("0.00");
                                    WS.Cells[rc, 21].Value = decimal.Parse(csvTableOrdersAndReceipts[i][7]).ToString("0.00");

                                    if (Math.Abs(detail.ActualCustomerExtended - decimal.Parse(csvTableOrdersAndReceipts[i][7])) < (decimal)0.02)
                                    {
                                        WS.Cells[rc, 21].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                        WS.Cells[rc, 21].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGreen);
                                    }
                                    else
                                    {
                                        WS.Cells[rc, 21].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                        WS.Cells[rc, 21].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightPink);
                                    }
                                    if (!NoQtyCheckNeeded.Contains(detail.FullDescription))
                                    {
                                        if (detail.Quantity == int.Parse(csvTableOrdersAndReceipts[i][6]))
                                        {
                                            WS.Cells[rc, 19].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                            WS.Cells[rc, 19].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGreen);
                                        }
                                        else
                                        {
                                            WS.Cells[rc, 19].Style.Fill.PatternType = ExcelFillStyle.Solid;
                                            WS.Cells[rc, 19].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightPink);
                                        }
                                    }*/
                                    rc++;
                                }
                                else
                                {
                                    printCommonValues(CurrentTrans.header, detail, WS, SumTotal, CurrentTrans.keyid, CurrentTrans.ListException);
                                    rc++;
                                }
                            }
                            else
                            {
                                printCommonValues(CurrentTrans.header, detail, WS, SumTotal, CurrentTrans.keyid, CurrentTrans.ListException);
                                rc++;
                            }
                        }
                        if (fromdataclasscsv.TryGetValue(csvTableOrdersAndReceipts[i][2], out List<DataClass> outputmissing) &&
                            !CurrentTrans.ListDetail.Where(x => x.ActualCustomerExtended > 0)
                            .Any(x => outputmissing.Any(y => textmismatch.Any(z => z.Item2.Trim() == y.DESCRIPTION.Trim() && x.FullDescription.ToUpper() == z.Item1.Trim().ToUpper()))))
                            csvrowsnotfound.Add(i); // ones like FFL-2608787
                    }
                    else
                    {
                        // shouldn't get here, we're only doing successes
                        //printCommonValues(i, WS);
                        //rc++;
                    }
                    // these are the ones we generated with no match
                    //foreach ((TransactionDetail.dbRow, TransactionHeader.dbRow) detailHeader in notmatched)
                    {
                        //printCommonValues(detailHeader.Item2, detailHeader.Item1, WS, SumTotal, CurrentTrans.keyid, CurrentTrans.ListException);
                        //WS.Cells[rc, 13].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        //WS.Cells[rc, 13].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightPink);
                        //rc++;
                    }
                    // these are the ones that were in the csv that we didn't find matches for
                    /*foreach (int missingi in csvrowsnotfound)
                    {
                        //printCommonValues(i, WS);
                        WS.Cells[rc, 13].Style.Fill.PatternType = ExcelFillStyle.Solid;
                        WS.Cells[rc, 13].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightPink);
                        WS.Cells[rc, 7].Value = csvTableOrdersAndReceipts[missingi][8];
                        WS.Cells[rc, 11].Value = csvTableOrdersAndReceipts[missingi][2];
                        WS.Cells[rc, 17].Value = "NO MATCH:";
                        WS.Cells[rc, 18].Value = csvTableOrdersAndReceipts[missingi][1];
                        WS.Cells[rc, 19].Value = decimal.Parse(csvTableOrdersAndReceipts[missingi][6]).ToString("0");
                        WS.Cells[rc, 20].Value = decimal.Parse(csvTableOrdersAndReceipts[missingi][5]).ToString("0.00");
                        WS.Cells[rc, 21].Value = decimal.Parse(csvTableOrdersAndReceipts[missingi][7]).ToString("0.00");
                        rc++;
                    }*/
                }
            }
            catch (Exception e)
            {
                logger.Error("TransactionList ProcessTransaction: " + e.Message);
                HasErrors = true;
            }
        }
        private void printCommonValues(TransactionHeader.dbRow header, TransactionDetail.dbRow detail, ExcelWorksheet myWS, decimal SumTotal, string keyid, List<TransactionException.dbRow> listException)
        {
            myWS.Cells[rc, 1].Value = header.CompanyID;
            myWS.Cells[rc, 2].Value = header.OwnerID;
            myWS.Cells[rc, 3].Value = header.SiteID.ToString();

            myWS.Cells[rc, 4].Value = header.CreatedMethod;
            myWS.Cells[rc, 5].Value = header.TransactionDateTime.ToOADate();
            myWS.Cells[rc, 6].Value = keyid;
            myWS.Cells[rc, 7].Value = header.TransactionReference;
            myWS.Cells[rc, 8].Value = header.Description;
            if (FirstHeader)
            {
                WS.Cells[rc, 18].Value = header.InvoiceExFuel + header.InvoiceFuel;
                FirstHeader = false;

                /*if (header.InvoiceExFuel == SumTotal)
                {
                    WS.Cells[rc, 15].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    WS.Cells[rc, 15].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGreen);
                }
                else
                {
                    WS.Cells[rc, 15].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    WS.Cells[rc, 15].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightPink);
                }*/
                if (listException != null && listException.Count > 0)
                    WS.Cells[rc, 19].Value = string.Join(", ", listException.Select(x => x.Description));
            }

            WS.Cells[rc, 9].Value = header.LastAmendedMethod;
            WS.Cells[rc, 10].Value = detail.RateCodeID;
            WS.Cells[rc, 11].Value = detail.RateCode;
            WS.Cells[rc, 12].Value = detail.ChargeDescription;
            WS.Cells[rc, 13].Value = detail.FullDescription;
            WS.Cells[rc, 14].Value = detail.Quantity;
            WS.Cells[rc, 15].Value = detail.ActualCustomerRate;
            WS.Cells[rc, 16].Value = detail.ActualCustomerExtended;
            if (detail.CalculatedFuel > 0)
                WS.Cells[rc, 17].Value = detail.CalculatedFuel;

            //WS.Cells[rc, 15].Value = decimal.Parse((detail.ActualCustomerExtended / detail.Quantity).ToString("0.00"));

        }
    }
}
