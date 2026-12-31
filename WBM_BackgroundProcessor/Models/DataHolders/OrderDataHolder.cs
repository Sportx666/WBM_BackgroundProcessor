using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.Extensions.Primitives;
using Microsoft.Identity.Client;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NLog;
using NLog.Targets;
using NLog.Web;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.Eventing.Reader;
using System.Net.Http.Headers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.AccessControl;
using System.Text;
using WBM_BackgroundProcessor.DataLookups;
using WBM_BackgroundProcessor.Models.Paperless_DB;
using WBM_BackgroundProcessor.Polling;
using wbm_common.DataObjects;
using wbm_common.NonDatabaseObjects;
using wbm_common.Paperless_DB_DataObjects;

namespace WBM_BackgroundProcessor.Models.DataHolders
{
    public class OrderDataHolder
    {
        private static Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();
        public OrderDataHolder(int CompanyID, int SiteID, int OwnerID)
        {
            DictActionRateCodeStat = new Dictionary<string, ActionRateCodeStat>();

            this.CompanyID = CompanyID;
            this.SiteID = SiteID;
            this.OwnerID = OwnerID;
        }

        #region Subclasses
        public class ActionRateCodeStat
        {
            public int ActionTypeID { get; set; }

            public int UnitTypeID { get; set; }

            public string ActionChargeCode { get; set; }

            public int Quantity { get; set; }

            public string ProductCode { get; set; }

            public int RateFunctionID { get; set; }

            public ActionRateCodeStat(int actionTypeID, int unitTypeID, string actionChargeCode, string ProductCode, int quantity = 0)
            {
                this.ActionTypeID = actionTypeID;
                this.UnitTypeID = unitTypeID;
                this.ActionChargeCode = actionChargeCode;
                this.ProductCode = ProductCode;
                this.Quantity = quantity;

                switch (actionTypeID)
                {
                    case 1: // Pick
                        if (UnitTypeID == 1)
                            RateFunctionID = 1;
                        else if (UnitTypeID == 2)
                            RateFunctionID = 2;
                        else RateFunctionID = 34;
                        break;
                    case 4: // Handle out
                        if (UnitTypeID == 1)
                            RateFunctionID = 10;
                        else
                            RateFunctionID = 11;
                        break;
                    case 5: // Load out
                        if (UnitTypeID == 1)
                            RateFunctionID = 13;
                        else
                            RateFunctionID = 14;
                        break;
                    default:
                        RateFunctionID = 41;
                        break;
                }
            }
        }

        public class ChargeDetails
        {
            public int RateChargeCodeID { get; set; }
            public string RateChargeCode { get; set; }
            public string Desciption { get; set; }

            public ChargeDetails(int RateChargeCodeID, string RateChargeCode, string Description)
            {
                this.RateChargeCodeID = RateChargeCodeID;
                this.RateChargeCode = RateChargeCode;
                this.Desciption = Description;
            }
        }

        public class TransactionDetailPreSort
        {
            public wbm_common.DataObjects.TransactionDetail.dbRow dbRow { get; set; }
            public int SortOrder { get; set; }

            public TransactionDetailPreSort(TransactionDetail.dbRow dbRow, int sortOrder)
            {
                this.dbRow = dbRow;
                SortOrder = sortOrder;
            }
        }

        public class LoadOut_PalletCount
        {
            public int Total_PalletCount { get; set; }

            public int Chep_Count { get; set; }

            public int Loscam_Count { get; set; }

            public int CTI_Count { get; set; }

            public int DelayDay_Count
            {
                get
                {
                    return Chep_Count + Loscam_Count;
                }
            }

            public LoadOut_PalletCount()
            {
                Total_PalletCount = 0;
                Chep_Count = 0;
                Loscam_Count = 0;
                CTI_Count = 0;
            }
        }

        #endregion

        public int OwnerID { get; set; }

        public string Owner_SourceOwnerID { get; set; }

        public int CompanyID { get; set; }

        public int SiteID { get; set; }

        public int CarrierID { get; set; }

        public List<CustomOptions.dbRow> ListCustomOptions { get; set; }

        #region Paperless Datatables

        // Paperless Datatables

        public PICK_HEAD_DW PickHeadDW { get; set; }

        private List<PICK_DETAIL_DW> _ListPickDetailDW;
        public List<PICK_DETAIL_DW> ListPickDetailDW
        {
            get { return _ListPickDetailDW; }
            set
            {
                _ListPickDetailDW = value;
            }
        }

        private List<STOCK_MOVE_DW> _ListStockMoveDW;

        public List<STOCK_MOVE_DW> ListStockMoveDW
        {
            get { return _ListStockMoveDW; }
            set
            {
                _ListStockMoveDW = value;
                SetListPALNO();
                SetListSKU();
            }
        }

        public List<string> ListPALNO { get; set; }

        public List<DB_TRANS> ListDBTrans { get; set; }

        public List<string> ListSKU { get; set; }

        public List<WBM_PALLET_DW_ASATINSERT> ListPalletAsInsert { get; set; }

        public List<PALLET_R_DW> ListPalletR { get; set; }

        public List<TRUCK_LOAD_DW> ListTruckLoadDW { get; set; }

        #endregion

        #region Warehouse Billing Module Datatables

        // Warehouse Billing Module Datatables

        public List<ActionRateCode.dbRow> ListActionRateCode { get; set; }

        public List<PriorityOrder.dbRow> ListPriorityOrder { get; set; }

        public List<CustomerAddressDefault.dbRow> ListCustomerAddressDefault { get; set; }
        private CustomerAddressDefault.dbRow CADUsed { get; set; }

        public CustomerAddress.dbRow CustomerAddress { get; set; }

        public List<Stock.dbRow> ListStock { get; set; }

        public List<ConnoteFee.dbRow> ListConnoteFee { get; set; }

        public List<Carrier.dbRow> ListCarrier { get; set; }
        public TransactionHolder TransactionHolder { get; set; }

        public List<RateCollection.dbRow> ListRateCollection { get; set; }

        public Dictionary<int, int> DictRateFunctionSortOrder { get; set; }

        public RateCode.dbRow MinCharge_RateCode { get; set; }

        public ZoneProcessing.dbRow ZoneProcessing { get; set; }

        public List<ProcessingRule.dbRow> ListProcessingRule { get; set; }

        public List<string> ListPallet_LoadedOutOnOtherOrder { get; set; }

        public List<string> ListPallet_FromOtherOrder { get; set; }
        #endregion

        private string _PaperlessOrderNumber = "";
        public string PaperlessOrderNumber
        {
            get
            {
                if (_PaperlessOrderNumber == "")
                {
                    if (PickHeadDW.PHEAD_ID.Length > 5)
                    {
                        _PaperlessOrderNumber = PickHeadDW.PHEAD_ID.Substring(5, PickHeadDW.PHEAD_ID.Length - 5);
                    }
                }
                return _PaperlessOrderNumber;
            }
        }

        public int SKUCount
        {
            get
            {
                if (ListSKU != null)
                {
                    return ListSKU.Count;
                }
                else
                {
                    return 0;
                }
            }
        }

        public int Pick_FullPalletCount { get; set; }
        public Decimal Pick_CartonCount { get; set; }

        public Decimal Pick_TotalCartonCount { get; set; }
        public Decimal Pick_OnlyCartonCount { get; set; }
        public Decimal Pick_SubractCartonCount { get; set; }
        public Decimal Pick_ItemCount { get; set; }

        public int PalletTypeChangedCount = 0;

        public int LoadOut_CartonCount { get; set; }
        public int HandleOut_WrapCounter { get; set; }

        private Boolean Calculated_IsPriority { get; set; }

        public int WrapOut_Pal { get; set; }
        public int NewPallet_Out { get; set; }

        public LoadOut_PalletCount LO_Pallet = new LoadOut_PalletCount();

        public int ConnoteLabelCount { get; set; }
        public string ConnoteFeeChargeCode { get; set; }
        public string CustomerAddress_ConnoteFeeChargeCode { get; set; }

        public Boolean ChargeInvoiceEnclosed { get; set; }
        public Boolean LineLevel_CartonPick { get; set; }

        public int PalletHireDelayDays { get; set; }

        private int ActionTypeID_Pick = 1;
        private int ActionTypeID_HandleOut = 4;
        private int ActionTypeID_LoadOut = 5;
        private int UnitTypeID_Carton = 1;
        private int UnitTypeID_Pallet = 2;
        private int UnitTypeID_Layer = 3;
        private int UnitTypeID_Inner = 4;
        private int UnitTypeID_Item = 5;

        private Boolean Zone_IsReceiving = false;
        private Boolean Zone_IsReserve = false;
        private Boolean Zone_IsPickFace = false;
        private Boolean Zone_IsCartonConsolidation = false;
        private Boolean Zone_IsCartonLoadOut = false;
        private Boolean Zone_IsPalletLoadOut = false;

        private Boolean CanCharge_Wrap = true;
        private Boolean CanCharge_Liner = true;
        private Boolean CanCharge_Cap = true;
        private Boolean CanCharge_InvEncl = true;
        private Boolean CanCharge_ConnoteFee = true;
        private Boolean CanCharge_PalHireDelay = true;
        private Boolean CanCharge_LabelOut = true;
        private Boolean CanCharge_LoadOut = true;
        private Boolean CanCharge_HandleOut = true;

        public Dictionary<string, ActionRateCodeStat> DictActionRateCodeStat { get; set; }
        public List<TransactionDetailPreSort> ListTransactionDetailPreSort = new List<TransactionDetailPreSort>();

        public List<string> ListDespatchMergedPallet = new List<string>();

        public List<string> ListExceptionNotes = new List<string>();
        public List<string> ListTransactionNotes = new List<string>();

        public StringBuilder debugString = new StringBuilder();

        // Processing
        #region processing

        #region Set Routines

        public void SetListPALNO()
        {
            // Build list of Pallet Licennce plates
            ListPALNO = new List<string>();

            if (ListStockMoveDW != null)
            {
                foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                {
                    if (!ListPALNO.Contains(sm.PAL_NO))
                    {
                        ListPALNO.Add(sm.PAL_NO);
                    }
                }
            }
        }

        public void SetListSKU()
        {
            // Build list of SKUs
            ListSKU = new List<string>();
            if (ListStockMoveDW != null)
            {
                foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                {
                    if (!ListSKU.Contains(sm.PRODUCT_CODE))
                    {
                        ListSKU.Add(sm.PRODUCT_CODE);
                    }
                }
            }
        }

        public void SetCarrierID()
        {
            if (ListCarrier != null)
            {
                Carrier.dbRow this_carrier = ListCarrier.Where(r => r.SiteID == SiteID && r.PublicID == PickHeadDW.CARRIER_CODE).FirstOrDefault();
                if (this_carrier != null)
                    CarrierID = this_carrier.ID;
            }

            if (CarrierID <= 0)
            {
                if (!string.IsNullOrEmpty(PickHeadDW.CARRIER_CODE))
                    ListExceptionNotes.Add("Carrier not found - " + PickHeadDW.CARRIER_CODE);
            }
        }

        public void CheckForDisposalCarrier()
        {
            Boolean IsDisposalCarrier = false;
            foreach (CustomOptions.dbRow coRow in ListCustomOptions)
            {
                if (coRow.PublicID == "DISPOSAL_CARRIER")
                {
                    if (CarrierID == coRow.CarrierID)
                    {
                        IsDisposalCarrier = true;
                        break;
                    }
                }
            }

            if (IsDisposalCarrier)
            {
                CanCharge_Cap = false;
                CanCharge_InvEncl = false;
                CanCharge_Liner = false;
                CanCharge_Wrap = false;
                CanCharge_ConnoteFee = false;
                CanCharge_PalHireDelay = false;
                CanCharge_LabelOut = false;
                CanCharge_LoadOut = false;
                CanCharge_HandleOut = false;
            }
        }

        public void SetCustomOptions()
        {
            // Line level pick charges or consolidated ?
            CustomOptions.dbRow testRow = ListCustomOptions.FirstOrDefault(r => r.PublicID == "ORD_PICK_CTN_LINELEVEL");

            if (testRow != null && testRow.boolean_1 == true)
            {
                LineLevel_CartonPick = true;
            }
            else
                LineLevel_CartonPick = false;
        }

        public void SetZoneProcessingFlags()
        {
            if (ZoneProcessing == null)
            {
                StringBuilder sb = new StringBuilder("Missing zone information");
                if (!string.IsNullOrEmpty(PickHeadDW.OUT_ZONE))
                    sb.Append(" - " + PickHeadDW.OUT_ZONE);
                ListExceptionNotes.Add(sb.ToString());
            }
            else
            {
                switch (ZoneProcessing.ZoneTypeID)
                {
                    case 1:
                        Zone_IsReceiving = true;
                        break;
                    case 2:
                        Zone_IsReserve = true;
                        break;
                    case 3:
                        Zone_IsPickFace = true;
                        break;
                    case 4:
                        Zone_IsCartonConsolidation = true;
                        break;
                    case 5:
                        Zone_IsCartonLoadOut = true;
                        break;
                    case 6:
                        Zone_IsPalletLoadOut = true;
                        break;
                }
            }
        }

        public void PreProcessData()
        {

            CalculateOrderPriority();
            ProcessCustomerAddress();
            SetZoneProcessingFlags();
            SetCarrierID();
            CheckForDisposalCarrier();
            SetCustomOptions();
        }

        public Boolean Order_Can
        {
            get
            {
                if (PickHeadDW != null)
                {
                    if (PickHeadDW.PHEAD_STATUS == "10")
                        return true;
                    else
                        return false;
                }
                else
                    return false;
            }
        }

        private void CalculateOrderPriority()
        {
            Calculated_IsPriority = false;
            PriorityOrder.dbRow found_row = null;

            if (ListPriorityOrder != null)
            {
                Boolean DisqualifyRule = false;

                foreach (PriorityOrder.dbRow po in ListPriorityOrder)
                {
                    // List is ordered by owner then site. 
                    // we will first choose the generic no owner, no site,
                    // then if there is a site,
                    // then if there is an owner,
                    // lastly if there is an owner and site

                    DisqualifyRule = false;


                    if (po.OrderPriority != PickHeadDW.PTY_NO)
                    {
                        // Not same priority
                        DisqualifyRule = true;
                    }

                    if (CompanyID > 0 && po.CompanyID != CompanyID)
                    {
                        // Not same company
                        DisqualifyRule = true;
                    }

                    if (!DisqualifyRule && (po.OwnerID > 0 && po.OwnerID != OwnerID))
                    {
                        // Not same owner
                        DisqualifyRule = true;
                    }

                    if (!DisqualifyRule && (po.SiteID > 0 && po.SiteID != SiteID))
                    {
                        // Not same site
                        DisqualifyRule = true;
                    }

                    if (!DisqualifyRule)
                    {
                        found_row = po;
                    }
                }

                if (found_row != null)
                {
                    Calculated_IsPriority = true;
                }
            }

        }

        private void ProcessCustomerAddress()
        {
            Boolean GotInvEncl = false;
            Boolean GotPalletHireDelayDays = false;

            if (CustomerAddress != null)
            {
                if (CustomerAddress.InvoiceEnclosed.HasValue)
                {
                    ChargeInvoiceEnclosed = CustomerAddress.InvoiceEnclosed.Value;
                    GotInvEncl = true;
                }

                if (CustomerAddress.PalletHireDelayDays.HasValue)
                {
                    PalletHireDelayDays = CustomerAddress.PalletHireDelayDays.Value;
                    GotPalletHireDelayDays = true;
                }
            }

            if (!GotInvEncl || !GotPalletHireDelayDays)
            {
                CustomerAddressDefault.dbRow found_row = null;
                Boolean DisqualifyRule = false;

                foreach (CustomerAddressDefault.dbRow cad in ListCustomerAddressDefault)
                {
                    // List is ordered by owner then site. 
                    // we will first choose the generic no owner, no site,
                    // then if there is a site,
                    // then if there is an owner,
                    // lastly if there is an owner and site

                    DisqualifyRule = false;

                    if (cad.CompanyID > 0 && cad.CompanyID != CompanyID)
                    {
                        DisqualifyRule = true;
                    }

                    if (!DisqualifyRule && (cad.OwnerID > 0 && cad.OwnerID != OwnerID))
                    {
                        DisqualifyRule = true;
                    }

                    if (!DisqualifyRule && (cad.SiteID > 0 && cad.SiteID != SiteID))
                    {
                        DisqualifyRule = true;
                    }

                    if (!DisqualifyRule)
                        found_row = cad;
                }
                if (found_row != null)
                {
                    CADUsed = found_row;
                    if (!GotInvEncl)
                        ChargeInvoiceEnclosed = found_row.InvoiceEnclosed;

                    if (!GotPalletHireDelayDays)
                        PalletHireDelayDays = found_row.PalletHireDelayDays;
                }
            }
        }

        #endregion

        #region Charge routines

        public void ORDER_MAN()
        {

            if (PickHeadDW.TO_HOST_DATE.HasValue)
            {
                // This is an EDI order, see ORDER_EDI
            }
            else
            {
                CreateTransactionDetailPreProcess(20, "Each", 1);
            }
        }

        public void ORDER_EDI()
        {

            if (PickHeadDW.TO_HOST_DATE.HasValue)
            {
                // This is an EDI order, 
                CreateTransactionDetailPreProcess(19, "Each", 1);
            }
            else
            {
                // Manual order - see ORDER_MAN
            }
        }

        public void ORDER_PRIORITY()
        {
            if (Calculated_IsPriority)
            {
                CreateTransactionDetailPreProcess(21, "Each", 1);
            }
        }

        public void INVENCL()
        {
            if (ChargeInvoiceEnclosed && CanCharge_InvEncl)
            {
                CreateTransactionDetailPreProcess(38, "Each", 1);
            }
        }
        public void PAL_DELAY()
        {
            if (PalletHireDelayDays > 0 && LO_Pallet.DelayDay_Count > 0 && CanCharge_PalHireDelay)
            {
                ChargeDetails cd = GetRateCollectionRateCodeIDRateChargeCodeDescription(37);

                StringBuilder FullDescription = new StringBuilder();
                FullDescription.Append("Pallet Hire Delay - " + LO_Pallet.DelayDay_Count.ToString() + " pallet");
                if (LO_Pallet.DelayDay_Count > 1)
                    FullDescription.Append("s");

                FullDescription.Append(" " + PalletHireDelayDays.ToString());

                if (PalletHireDelayDays > 1)
                    FullDescription.Append(" days");
                else
                    FullDescription.Append(" day");

                if (cd.RateChargeCodeID == 0)
                {
                    int i = 1;
                }

                CreateTransactionDetail(cd.RateChargeCodeID, cd.RateChargeCode, "Per Pallet Per Day", FullDescription.ToString(),
                    PalletHireDelayDays * LO_Pallet.DelayDay_Count, 37);
            }
        }

        public void ORD_PICK()
        {
            foreach (ActionRateCodeStat arc_stat in DictActionRateCodeStat.Values)
            {
                if (arc_stat.ActionTypeID == ActionTypeID_Pick)
                {
                    CreateTransactionDetailPreProcess(arc_stat.RateFunctionID, arc_stat.ActionChargeCode, "Each", arc_stat.Quantity, arc_stat.ProductCode);
                }
            }
        }

        public void WRAPOUT_PAL()
        {
            if (WrapOut_Pal > 0 && CanCharge_Wrap)
            {
                // CHeck to xee that we're not charging mroe wraps than pallets loaded out

                // Change WrapOut_Pal as this is also used for caps, liners
                if (WrapOut_Pal > LO_Pallet.Total_PalletCount)
                    WrapOut_Pal = LO_Pallet.Total_PalletCount;

                CreateTransactionDetailPreProcess(26, "Each", WrapOut_Pal);
            }
        }

        public void ORD_CAPOUT_PAL()
        {
            // Caps are same logic as pallet wraps but some owners may not have liners; so this is separate
            if (NewPallet_Out > 0 && CanCharge_Cap)
            {
                CreateTransactionDetailPreProcess(52, "Each", WrapOut_Pal);
            }
        }
        public void ORD_LINEROUT_PAL()
        {
            // Liners are same logic as pallet wraps but some owners may not have liners; so this is separate
            if (NewPallet_Out > 0 && CanCharge_Liner)
            {
                CreateTransactionDetailPreProcess(53, "Each", WrapOut_Pal);
            }
        }


        public void LABELOUT()
        {
            if (ConnoteLabelCount > 0 && CanCharge_LabelOut)
            {
                CreateTransactionDetailPreProcess(35, "Each", ConnoteLabelCount);
            }
        }

        public void HANDLE_OUT()
        {
            if (CanCharge_HandleOut)
            {
                foreach (ActionRateCodeStat arc_stat in DictActionRateCodeStat.Values)
                {
                    if (arc_stat.ActionTypeID == ActionTypeID_HandleOut)
                    {
                        CreateTransactionDetailPreProcess(arc_stat.RateFunctionID, arc_stat.ActionChargeCode, "Each", arc_stat.Quantity);
                    }
                }
            }
        }

        public void LOAD_OUT()
        {
            if (CanCharge_LoadOut)
            {
                foreach (ActionRateCodeStat arc_stat in DictActionRateCodeStat.Values)
                {
                    if (arc_stat.ActionTypeID == ActionTypeID_LoadOut)
                    {
                        CreateTransactionDetailPreProcess(arc_stat.RateFunctionID, arc_stat.ActionChargeCode, "Each", arc_stat.Quantity);
                    }
                }
            }
        }


        public void CONNOTE()
        {
            // order of charges to consider
            // 1. The Connote Fee row that matches the customer address ID and carrier
            // 2. The Connote Fee row that matches the customer address ID only (carrier 0)
            // 3. The Customer Address that matches the customer
            // 4. The generic Connote Fee row that matches the Carrier, then site, then owner
            // 5. The generic Connote Fee row with no Carrier that matches site, then owner

            // also important to note that if say 1 or 2 have a NOCHARGE there they will still be picked and then later on that charge will
            // be deleted/not contribute to the cost. Any found charges that are empty will be skipped over as if nothing was found
            // Connote fee for location on carrier is most specific, then going through 1-5 only the site and owner matching is least specific
            // while still being application
            // if 1 doesn't exist, 2 has '', 3 has NOCHARGE and 4 has CONNOTE. We find 2, then move to 3 and use that. it will just not produce a charge
            // if 3 was empty we would continue to 4 and use that.

            // internal priority order
            string RateCollectionRateChargeCode = "";

            if (CustomerAddress != null && CustomerAddress.Connote_RateCollectionRateChargeCode != "")
                CustomerAddress_ConnoteFeeChargeCode = CustomerAddress.Connote_RateCollectionRateChargeCode;

                if (CanCharge_ConnoteFee)
            {
                List<ConnoteFee.dbRow> completecustomerCFmatch = ListConnoteFee.Where(x => CustomerAddress != null 
                        && (x.CarrierID == 0 || x.CarrierID == CarrierID)).ToList();
                // Here if we get one result, ordering a list of 1 does nothing and we take that one result.
                // If there's two, one that has carrier wildcard and one that matches the order desc will mean match is first in the list and we take that
                if (completecustomerCFmatch.Count() > 0)
                {
                    // so take matching carrier first
                    RateCollectionRateChargeCode = completecustomerCFmatch.OrderByDescending(x => x.CarrierID).First().RateCollectionRateChargeCode;
                }


                if (RateCollectionRateChargeCode == "")
                {
                    if (!string.IsNullOrEmpty(CustomerAddress_ConnoteFeeChargeCode))
                        RateCollectionRateChargeCode = CustomerAddress_ConnoteFeeChargeCode;

                    if (RateCollectionRateChargeCode == "")
                    {
                        // generic matches
                        List<ConnoteFee.dbRow> genericCFmatches = ListConnoteFee.Where(x => 
                            (x.CarrierID == 0 || x.CarrierID == CarrierID)
                            && (x.CompanyID == 0 || x.CompanyID == CompanyID)
                            && (x.OwnerID == 0 || x.OwnerID == OwnerID)
                            && (x.SiteID == 0 || x.SiteID == SiteID)).ToList();

                        if (genericCFmatches.Count() > 0)
                        {
                            // If there is no match on carrierID - we then look for rows where carrierID = 0 and in order:
                            // here a set of (Carrier = no match, Site = match), (Carrier = no match, Site = no match), (Carrier = match, Site = match)
                            // will pick double match at front of list
                            ConnoteFee.dbRow restCFmatch = genericCFmatches.OrderByDescending(x => x.CarrierID)
                                .ThenByDescending(x => x.SiteID).ThenByDescending(x => x.OwnerID).First();
                            RateCollectionRateChargeCode = restCFmatch.RateCollectionRateChargeCode;
                        }
                    }
                }
                if (RateCollectionRateChargeCode != "")
                {
                    ConnoteFeeChargeCode = RateCollectionRateChargeCode;
                    CreateTransactionDetailPreProcess(36, ConnoteFeeChargeCode, "Each", 1);
                }
            }

        }

        #endregion

        public string failedErrorMessage = "";
        public bool ProcessOrder()
        {
            if (TransactionHolder == null || TransactionHolder.TransactionHeader_Row == null)
            {
                TransactionHolder = new TransactionHolder();
                TransactionHolder.TransactionHeader_Row = new TransactionHeader.dbRow();
                CreateTransactionHeader();
            }
            else
            {
                TransactionHolder.TransactionHeader_Row.InvoiceExFuel = 0;
                TransactionHolder.TransactionHeader_Row.InvoiceExGST = 0;
                TransactionHolder.TransactionHeader_Row.InvoiceFuel = 0;
                TransactionHolder.TransactionHeader_Row.InvoiceGST = 0;
            }
            if (TransactionHolder.ListTransactionDetail == null)
                TransactionHolder.ListTransactionDetail = new List<TransactionDetail.dbRow>();

            if (TransactionHolder.PaperlessTransactionXref_Row == null)
                CreatePaperlessTransactionXRef();

            PreProcessData();

            if (!Process_Pick())
                return false;

            Preprocess_LoadOut();

            if (!Process_HandleOut())
                return false;

            if (!Process_LoadOut())
                return false;

            if (PickHeadDW == null)
            {
                failedErrorMessage = "OrderDataHolder Process Order: No PickHeads to work with";
                logger.Error(failedErrorMessage);
                return false;
            }

            foreach (ProcessingRule.dbRow pr in ListProcessingRule)
            {
                switch (pr.ProcessID)
                {
                    case 15:
                        // ORD_MAN
                        ORDER_MAN();
                        break;
                    case 16:
                        // ORD_EDI
                        ORDER_EDI();
                        break;
                    case 17:
                        // ORD_PRIORITY
                        ORDER_PRIORITY();
                        break;
                    case 18:
                        // ORD_INV_ENCL
                        INVENCL();
                        break;
                    case 19:
                        // ORD_PICK
                        ORD_PICK();
                        break;
                    case 20:
                        // ORD_WRAPOUT_PAL
                        WRAPOUT_PAL();
                        break;
                    case 21:
                        // ORD_CONLABEL
                        LABELOUT();
                        break;
                    case 22:
                        // ORD_HANDLEOUT
                        HANDLE_OUT();
                        break;
                    case 23:
                        // ORD_LOADOUT
                        LOAD_OUT();
                        break;
                    case 24:
                        // ORD_CONNOTE
                        CONNOTE();
                        break;
                    case 25:
                        // PALHIRE_DELAY
                        PAL_DELAY();
                        break;
                    case 26:
                        // MINORDER
                        break;
                    case 35:
                        // CAP OUT
                        ORD_CAPOUT_PAL();
                        break;
                    case 36:
                        // LINER OUT
                        ORD_LINEROUT_PAL();
                        break;
                    default:
                        // should not be here...
                        break;
                }
            }

            ProcessCustomOptions();

            SortTransactionDetail();

            ProcessExceptions();

            if (addDebug)
                AddDebugInfo();
            TransactionHolder.TransactionHeader_Row.LastAmendedMethod = debugString.ToString();
            return true;
        }

        public bool addDebug = false;

        public void AddDebugInfo()
        {
            debugString.Append("Carrier: " + PickHeadDW.CARRIER_CODE + " - " + CarrierID.ToString() + ", ");
            debugString.Append("Zone: " + PickHeadDW.OUT_ZONE + " ");
            if (ZoneProcessing != null)
            {
                debugString.Append("Zone: ");
                if (Zone_IsReceiving)
                {
                    debugString.Append("Rcv ");
                }
                if (Zone_IsReserve)
                {
                    debugString.Append("Rsv ");
                }
                if (Zone_IsPickFace)
                {
                    debugString.Append("Pck ");
                }
                if (Zone_IsCartonConsolidation)
                {
                    debugString.Append("Con ");
                }
                if (Zone_IsCartonLoadOut)
                {
                    debugString.Append("Ctn ");
                }
                if (Zone_IsPalletLoadOut)
                {
                    debugString.Append("Pal ");
                }
            }
            else
            {
                debugString.Append("ZP null, ");
            }

            debugString.Append("Load: " + PickHeadDW.LOAD_NO + ", ");

            if (LO_Pallet.Total_PalletCount > 0)
            {
                debugString.Append("Pal LO " + LO_Pallet.Total_PalletCount + ": ");

                if (LO_Pallet.Chep_Count > 0)
                    debugString.Append("C " + LO_Pallet.Chep_Count + " ");

                if (LO_Pallet.Loscam_Count > 0)
                    debugString.Append("L " + LO_Pallet.Loscam_Count + " ");

                if (LO_Pallet.CTI_Count > 0)
                    debugString.Append("P " + LO_Pallet.CTI_Count + " ");
            }
            debugString.Append("PH LO " + PickHeadDW.PAL_TYPE_COUNTED + " " + PickHeadDW.PAL_TYPE_ENTERED + ", ");

            if (ListPickDetailDW != null)
            {
                int CountPWD = Convert.ToInt32(ListPickDetailDW.Sum(r => r.QTY_PICKED));

                if (CountPWD != Pick_TotalCartonCount)
                {
                    debugString.Append("Mismatch Det: " + CountPWD.ToString() + " - SM: " + Pick_TotalCartonCount + ", ");
                }
            }

            if (CustomerAddress != null)
                debugString.Append("CustAdd: " + CustomerAddress.Name + ", ");

            if (CADUsed != null)
                debugString.Append("CustAddD: " + CADUsed.PublicID + ", ");
        }

        #region Transaction Procssing
        public void CreateTransactionHeader()
        {
            TransactionHolder.TransactionHeader_Row.CompanyID = CompanyID;
            TransactionHolder.TransactionHeader_Row.OwnerID = OwnerID;
            TransactionHolder.TransactionHeader_Row.SiteID = SiteID;
            TransactionHolder.TransactionHeader_Row.TransactionSourceID = 1; // Paperless
            if (PickHeadDW.DEL_DATE.HasValue)
                TransactionHolder.TransactionHeader_Row.TransactionDateTime = PickHeadDW.DEL_DATE.Value;
            else
                TransactionHolder.TransactionHeader_Row.TransactionDateTime = PickHeadDW.DATE_RECV.Value;

            TransactionHolder.TransactionHeader_Row.TransactionTypeID = 1; // Order
            TransactionHolder.TransactionHeader_Row.TransactionReference = PaperlessOrderNumber;
            TransactionHolder.TransactionHeader_Row.Description = Owner_SourceOwnerID;
            TransactionHolder.TransactionHeader_Row.Description = PickHeadDW.CUST_NAME + ", " + PickHeadDW.CUST_SUB;
            TransactionHolder.TransactionHeader_Row.InvoiceHeaderID = 0;
            TransactionHolder.TransactionHeader_Row.CreatedDateTime = DateTime.Now;
            TransactionHolder.TransactionHeader_Row.CreatedMethod = "WBM_BGProcessor";
            TransactionHolder.TransactionHeader_Row.CreatedUserID = GS.selfUserID;
            TransactionHolder.TransactionHeader_Row.LastAmendedDateTime = TransactionHolder.TransactionHeader_Row.CreatedDateTime;
            TransactionHolder.TransactionHeader_Row.LastAmendedMethod = "";
            TransactionHolder.TransactionHeader_Row.LastAmendedUserID = TransactionHolder.TransactionHeader_Row.CreatedUserID;
            TransactionHolder.TransactionHeader_Row.CanInvoice = true;
        }

        public void CreatePaperlessTransactionXRef()
        {
            TransactionHolder.PaperlessTransactionXref_Row = new PaperlessTransactionXref.dbRow();
            TransactionHolder.PaperlessTransactionXref_Row.CompanyID = CompanyID;
            TransactionHolder.PaperlessTransactionXref_Row.PaperlessKeyID = PaperlessOrderNumber;
            TransactionHolder.PaperlessTransactionXref_Row.PaperlessDataTypeID = 1; // Order, 2 is Purchase Order
            TransactionHolder.PaperlessTransactionXref_Row.ReferenceNumber = PaperlessOrderNumber; // one of these should change
            TransactionHolder.PaperlessTransactionXref_Row.TransactionHeaderID = TransactionHolder.TransactionHeader_Row.ID;
            TransactionHolder.PaperlessTransactionXref_Row.CreatedDateTime = TransactionHolder.TransactionHeader_Row.CreatedDateTime;
            TransactionHolder.PaperlessTransactionXref_Row.CreatedMethod = TransactionHolder.TransactionHeader_Row.CreatedMethod;
            TransactionHolder.PaperlessTransactionXref_Row.CreatedUserID = TransactionHolder.TransactionHeader_Row.CreatedUserID;
            TransactionHolder.PaperlessTransactionXref_Row.LastAmendedDateTime = TransactionHolder.TransactionHeader_Row.LastAmendedDateTime;
            TransactionHolder.PaperlessTransactionXref_Row.LastAmendedMethod = TransactionHolder.TransactionHeader_Row.LastAmendedMethod;
            TransactionHolder.PaperlessTransactionXref_Row.LastAmendedUserID = TransactionHolder.TransactionHeader_Row.LastAmendedUserID;
        }

        public void CreateTransactionDetailPreProcess(int RateFunctionID, string ChargeBy, int Quantity, string ProductCode = "")
        {
            ChargeDetails cd = GetRateCollectionRateCodeIDRateChargeCodeDescription(RateFunctionID);

            string ChargeDescription = null;
            if (ProductCode != "")
                ChargeDescription = cd.Desciption + " - " + ProductCode;
            else
                ChargeDescription = cd.Desciption;

            if (cd.RateChargeCodeID == 0)
            {
                failedErrorMessage = "Could not find RateChargeCodeID: RateFunction " + RateFunctionID.ToString();
            }

            CreateTransactionDetail(cd.RateChargeCodeID, cd.RateChargeCode, ChargeBy, ChargeDescription, Quantity, RateFunctionID);
        }

        public void CreateTransactionDetailPreProcess(int RateFunctionID, string RateChargeCode, string ChargeBy, int Quantity, string ProductCode = "")
        {
            if (RateChargeCode != "NOCHARGE")
            {
                ChargeDetails cd = GetRateCollectionRateCodeIDRateChargeCodeDescription(0, RateChargeCode);

                string ChargeDescription = null;
                if (ProductCode != "")
                    ChargeDescription = cd.Desciption + " - " + ProductCode;
                else
                    ChargeDescription = cd.Desciption;

                if (cd.RateChargeCodeID == 0)
                {
                    failedErrorMessage = "Could not find RateChargeCodeID: RateFunction " + RateFunctionID.ToString() + ", " + RateChargeCode;
                }


                CreateTransactionDetail(cd.RateChargeCodeID, cd.RateChargeCode, ChargeBy, ChargeDescription, Quantity, RateFunctionID);
            }
        }


        public void CreateTransactionDetail(int RateCodeID, string RateChargeCode, string ChargeBy, string FullDescription,
            int Quantity, int RateFunctionID)
        {
            if (RateChargeCode != "NOCHARGE")
            {
                TransactionDetail.dbRow tdRow = new TransactionDetail.dbRow();
                tdRow.RateCode = RateChargeCode;

                // We have code here to ensure only one charge per rate code but this is now no longer valid as 
                // we have line level picks, and secondardy wrap charges
                // Not sure if this was to find a but but will comment out for now

                //TransactionDetail.dbRow tdRowExist = TransactionHolder.ListTransactionDetail.FirstOrDefault(x => x.RateCode == tdRow.RateCode);
                //if (tdRowExist != null)
                //    tdRow = tdRowExist;
                //else
                // {
                tdRow.CompanyID = TransactionHolder.TransactionHeader_Row.CompanyID;
                tdRow.OwnerID = TransactionHolder.TransactionHeader_Row.OwnerID;
                tdRow.SiteID = TransactionHolder.TransactionHeader_Row.SiteID;
                tdRow.TransactionHeaderID = 0;
                tdRow.CreatedDateTime = TransactionHolder.TransactionHeader_Row.CreatedDateTime;
                tdRow.CreatedMethod = TransactionHolder.TransactionHeader_Row.CreatedMethod;
                tdRow.CreatedUserID = TransactionHolder.TransactionHeader_Row.CreatedUserID;
                tdRow.LastAmendedDateTime = TransactionHolder.TransactionHeader_Row.LastAmendedDateTime;
                tdRow.LastAmendedMethod = TransactionHolder.TransactionHeader_Row.LastAmendedMethod;
                tdRow.LastAmendedUserID = TransactionHolder.TransactionHeader_Row.LastAmendedUserID;


                //}
                tdRow.TransactionDateTime = TransactionHolder.TransactionHeader_Row.TransactionDateTime;
                tdRow.RateCodeID = RateCodeID;
                tdRow.ChargeDescription = ChargeBy;
                tdRow.FullDescription = FullDescription;
                tdRow.Quantity = Quantity;

                int SortOrder = 0;
                DictRateFunctionSortOrder.TryGetValue(RateFunctionID, out SortOrder);

                ListTransactionDetailPreSort.Add(new TransactionDetailPreSort(tdRow, SortOrder));

            }
        }

        public void SortTransactionDetail()
        {
            int SortOrder = 0;
            List<TransactionDetailPreSort> SortedList = ListTransactionDetailPreSort.OrderBy(r => r.SortOrder).ToList();
            foreach (TransactionDetailPreSort t in SortedList)
            {
                t.dbRow.SortOrder = SortOrder;
                TransactionHolder.ListTransactionDetail.Add(t.dbRow);
                SortOrder++;
            }
        }


        #endregion

        #region Exception processing
        private void ProcessExceptions()
        {
            if (!String.IsNullOrEmpty(failedErrorMessage))
            {
                ListExceptionNotes.Add(failedErrorMessage);
            }

            if (ListTransactionNotes.Count > 0)
            {
                ListExceptionNotes.AddRange(ListTransactionNotes);

                TransactionNotes.dbRow nrow = new TransactionNotes.dbRow();
                StringBuilder sb = new StringBuilder();
                foreach (string tn in ListTransactionNotes)
                {
                    sb.AppendLine(tn);
                }

                nrow.NoteText = sb.ToString();
                nrow.NoteTypeID = 0;

                TransactionHolder.ListTransactionNotes = new List<TransactionNotes.dbRow>();
                TransactionHolder.ListTransactionNotes.Add(nrow);
            }

            if (ListExceptionNotes.Count > 0)
            {
                if (TransactionHolder.ListTransactionException == null)
                    TransactionHolder.ListTransactionException = new List<TransactionException.dbRow>();
                foreach (string note in ListExceptionNotes)
                {
                    TransactionException.dbRow erow = new TransactionException.dbRow();
                    erow.Description = note;
                    erow.ClearedFlag = false;
                    erow.TransactionExceptionTypeID = 1;

                    TransactionHolder.ListTransactionException.Add(erow);

                }
            }
        }

        #endregion

        public bool Process_Pick()
        {
            Stock.dbRow stock_row = null;
            Decimal qty = 0;

            int this_unitTypeID = 0;
            Boolean IsPick = false;
            Boolean IsMerge = false;

            int LineCount = 0;

            foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
            {
                #region Calculate Pick charges

                IsPick = false;
                IsMerge = false;
                LineCount++;

                int Move_Quantity = 0;

                if (sm.MOVE_QTY.HasValue)
                {
                    Move_Quantity = Convert.ToInt32(sm.MOVE_QTY.Value);
                }

                switch (sm.MOVE_TYPE)
                {
                    case "FULL.PICK":
                        Pick_FullPalletCount++;
                        this_unitTypeID = UnitTypeID_Pallet;
                        IsPick = true;
                        break;
                    case "PART.PCK":
                        this_unitTypeID = UnitTypeID_Carton;
                        Pick_CartonCount += Move_Quantity;
                        IsPick = true;
                        break;
                    case "DESP.MERGE":
                        IsMerge = true;
                        break;
                    default:
                        // Is not a pick
                        break;
                }

                if (IsPick && Move_Quantity > 0)
                {
                    Pick_TotalCartonCount += Move_Quantity;

                    if (this_unitTypeID == UnitTypeID_Carton)
                    {
                        Pick_OnlyCartonCount += Move_Quantity;
                    }

                    stock_row = GetStockRow(sm.PRODUCT_CODE);

                    // Count MOVE.QTY grouped on ActionChargeCode
                    if (stock_row != null)
                    {
                        // need to check if it is a carton pick with an exact multiple of a pick layer since then we charge layer
                        if (this_unitTypeID == UnitTypeID_Carton && stock_row.LayerPickEligible && Move_Quantity % stock_row.ItemsPerLayer == 0)
                        {
                            this_unitTypeID = UnitTypeID_Layer;

                            Process_Pick_ActionChargeCode(stock_row, this_unitTypeID, (Move_Quantity / stock_row.ItemsPerLayer));
                        }

                        // Check to see if this is an item pick
                        if (this_unitTypeID == UnitTypeID_Carton && stock_row.ItemsPerCarton > 0)
                        {
                            // We could have a quantity that's an exact match for the number of items in carton in which case, 
                            // this is whole carton picks instead of item level

                            // We could have 1 or more whole cartons, plus loose

                            // We could have only loose

                            int WholeCartons = Move_Quantity / stock_row.ItemsPerCarton;

                            int LooseItems = Move_Quantity - (WholeCartons * stock_row.ItemsPerCarton);

                            if (WholeCartons > 0)
                            {
                                Process_Pick_ActionChargeCode(stock_row, UnitTypeID_Carton, WholeCartons);
                            }

                            if (LooseItems > 0)
                            {
                                // When we pick items, these count as 1 carton for labelling purposes
                                // We'll need to remove the carton count from the tally

                                Pick_SubractCartonCount += Move_Quantity;
                                Pick_ItemCount += LooseItems;
                                Process_Pick_ActionChargeCode(stock_row, UnitTypeID_Item, LooseItems);
                            }
                        }
                        else
                        {
                            if (this_unitTypeID == UnitTypeID_Pallet)
                            {
                                // Quantity is 1 for 1 pallet.
                                Process_Pick_ActionChargeCode(stock_row, this_unitTypeID, 1);
                            }
                            else
                            {
                                // Must be cartons
                                Process_Pick_ActionChargeCode(stock_row, this_unitTypeID, Move_Quantity);
                            }
                        }
                    }
                    else
                    {
                        failedErrorMessage = "OrderDataHolder Process Pick: No pick stock row was found: " + sm.PRODUCT_CODE + ", " + sm.MOVE_TYPE + ", " + PaperlessOrderNumber;
                        logger.Error(failedErrorMessage);
                        return false;
                    }
                }
                else if (IsMerge)
                {
                    // Make a list of merged Pallet numbers
                    if (!ListDespatchMergedPallet.Contains(sm.PAL_NO))
                        ListDespatchMergedPallet.Add(sm.PAL_NO);
                }

                #endregion
            }
            return true;
        }

        private Boolean Process_Pick_ActionChargeCode(wbm_common.DataObjects.Stock.dbRow stock_row, int this_unitTypeID, int Move_Quantity)
        {
            Boolean rtnVal = true;
            string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_Pick, this_unitTypeID);

            if (ActionChargeCode != "")
            {
                Process_Pick_Arc_Stat(this_unitTypeID, ActionChargeCode, Move_Quantity, stock_row.ProductCode);
            }
            else
            {
                rtnVal = false;
                failedErrorMessage = "OrderDataHolder Process Pick: No Action Charge Code was found for pick stock row: " + stock_row.ProductCode;
                logger.Error(failedErrorMessage);
            }

            return rtnVal;
        }

        private Boolean Process_Pick_Arc_Stat(int this_unitTypeID, string ActionChargeCode, int Move_Quantity, string ProductCode)
        {
            Boolean rtnVal = true;

            // If we are line level charging for cartons, then we need a new entry for each product SKU; do not consolidate by ActionChargeCode
            String DictKey = null;
            String ArcStatProductCode = null;

            if (LineLevel_CartonPick && (this_unitTypeID == UnitTypeID_Carton || this_unitTypeID == UnitTypeID_Item))
            {
                DictKey = ProductCode + "-" + this_unitTypeID;
                ArcStatProductCode = ProductCode;
            }
            else
            {
                DictKey = ActionChargeCode;
                ArcStatProductCode = "";
            }
            ActionRateCodeStat arc_stat = null;
            if (DictActionRateCodeStat.ContainsKey(DictKey))
            {
                arc_stat = DictActionRateCodeStat[DictKey];
            }
            else
            {
                arc_stat = new ActionRateCodeStat(ActionTypeID_Pick, this_unitTypeID, ActionChargeCode, ArcStatProductCode);

                DictActionRateCodeStat.Add(DictKey, arc_stat);
            }

            arc_stat.Quantity += Move_Quantity;

            return rtnVal;
        }


        public bool Process_HandleOut()
        {
            Boolean rtnVal = true;

            // This only applies to pallet out zones

            if (Zone_IsPalletLoadOut)
            {

                #region full pallet pick cartons merged to other pallets
                // If we pick a pallet from reserve, it has a licence plate - PAL_NO
                // if this PAL_NO is not on truck load, then it means the cartons that were on that pallet
                // must have been handled onto a different pallet. 

                // There is also a curio that full picks that have had cartons move off them via despatch merge
                // looks like part picks in PICK_DETAIL - the dest pallet number will now be the the one it merged to therefore, different from source
                // therefore, looks like a part pick.

                // Therefore, we need to use STOCK.MOVE to find list of full picks.

                List<string> List_Truck_PAL_NO = new List<string>();

                foreach (TRUCK_LOAD_DW trow in ListTruckLoadDW)
                {
                    if (!List_Truck_PAL_NO.Contains(trow.ACT_PALLET))
                        List_Truck_PAL_NO.Add(trow.ACT_PALLET);
                }

                if (List_Truck_PAL_NO.Count == 0)
                {
                    ListExceptionNotes.Add("No pallets found on truck load, using TR.LOAD from STOCK.MOVE.DW. Please check handle & load out fees");

                    foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                    {
                        if (sm.MOVE_TYPE == "TR.LOAD")
                        {
                            if (!List_Truck_PAL_NO.Contains(sm.PAL_NO))
                                List_Truck_PAL_NO.Add(sm.PAL_NO);
                        }
                    }
                }

                wbm_common.DataObjects.Stock.dbRow stock_row = null;

                Decimal qty = 0;
                int qty_as_int = 0;
                Boolean GotOne = false;

                StringBuilder exception_sb = new StringBuilder();
                StringBuilder note_sb = new StringBuilder();
                string exception_csep = "";
                string note_csep = "";

                HandleOut_WrapCounter = 0;

                foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                {
                    if (sm.MOVE_TYPE == "FULL.PICK")
                    {
                        if (!List_Truck_PAL_NO.Contains(sm.PAL_NO))
                        {
                            // We have a pallet that's picked but not in load; these cartons got handled

                            stock_row = GetStockRow(sm.PRODUCT_CODE);

                            if (stock_row != null)
                            {
                                string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_HandleOut, UnitTypeID_Carton);

                                if (ActionChargeCode != null)
                                {
                                    ActionRateCodeStat arc_stat = null;
                                    if (DictActionRateCodeStat.ContainsKey(ActionChargeCode))
                                    {
                                        arc_stat = DictActionRateCodeStat[ActionChargeCode];
                                    }
                                    else
                                    {
                                        arc_stat = new ActionRateCodeStat(ActionTypeID_HandleOut, UnitTypeID_Carton, ActionChargeCode, sm.PRODUCT_CODE);

                                        DictActionRateCodeStat.Add(ActionChargeCode, arc_stat);
                                    }

                                    qty = sm.MOVE_QTY.HasValue ? sm.MOVE_QTY.Value : 0;
                                    qty_as_int = Convert.ToInt32(qty);
                                    arc_stat.Quantity += qty_as_int;

                                    if (ListDespatchMergedPallet.Contains(sm.PAL_NO))
                                        note_sb.AppendLine("Pallet " + sm.PAL_NO + " merged , " + qty_as_int + " cartons moved to another pallet");
                                    else
                                    {
                                        exception_sb.AppendLine("Pallet " + sm.PAL_NO + " not found on load out, assume cartons moved to another pallet - " + qty_as_int + " " + stock_row.ProductCode);
                                    }
                                }
                            }
                            else
                            {
                                // No stock row ?
                            }
                        }
                        else
                        {
                            // Lets see if this pallet got merged to another order
                            if (ListPallet_LoadedOutOnOtherOrder.Contains(sm.PAL_NO))
                            {
                                stock_row = GetStockRow(sm.PRODUCT_CODE);

                                if (stock_row != null)
                                {
                                    string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_HandleOut, UnitTypeID_Carton);

                                    if (ActionChargeCode != null)
                                    {
                                        ActionRateCodeStat arc_stat = null;
                                        if (DictActionRateCodeStat.ContainsKey(ActionChargeCode))
                                        {
                                            arc_stat = DictActionRateCodeStat[ActionChargeCode];
                                        }
                                        else
                                        {
                                            arc_stat = new ActionRateCodeStat(ActionTypeID_HandleOut, UnitTypeID_Carton, ActionChargeCode, sm.PRODUCT_CODE);

                                            DictActionRateCodeStat.Add(ActionChargeCode, arc_stat);
                                        }

                                        qty = sm.MOVE_QTY.HasValue ? sm.MOVE_QTY.Value : 0;
                                        qty_as_int = Convert.ToInt32(qty);
                                        arc_stat.Quantity += qty_as_int;

                                        note_sb.AppendLine("Pallet " + sm.PAL_NO + " merged , " + qty_as_int + " cartons moved to another order");
                                    }
                                }
                                else
                                {
                                    // No stock row ?
                                }

                            }
                        }
                    }
                }
                if (GotOne)
                {
                    exception_sb.Insert(0, "Carton handling applied. Please check wrap quantity is correct ");
                    ListExceptionNotes.Add(exception_sb.ToString());
                    HandleOut_WrapCounter = 1;
                }

                if (note_sb.Length > 0)
                {
                    ListTransactionNotes.Add(note_sb.ToString());
                }


                #endregion

                #region Full pallet picks on one type of pallet, moved to another eg plain to chep
                // Here we need to carton handling 

                GotOne = false;
                exception_sb.Clear();
                exception_csep = "";

                if (!string.IsNullOrEmpty(PickHeadDW.PAL_TYPE_ENTERED.Trim()))
                {
                    // Only if we have pallets
                    string TargetPalletType = PickHeadDW.PAL_TYPE_ENTERED.Trim();

                    // ensure we use same types for ones which are actually same eg C and OC
                    TargetPalletType = SetPalletType(TargetPalletType);

                    if (TargetPalletType == "N")
                    {
                        // This is supposed to indicate no pallets loaded
                    }
                    else
                    {
                        WBM_PALLET_DW_ASATINSERT insPal;

                        foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                        {
                            if (sm.MOVE_TYPE == "FULL.PICK")
                            {
                                // Check the type of pallet

                                Result<string> paltype_R = GetPalletType(sm.PAL_NO);

                                if (paltype_R.IsSuccess)
                                {
                                    string PalType = SetPalletType(paltype_R.Value);

                                    if (PalType != TargetPalletType)
                                    {
                                        PalletTypeChangedCount++;
                                        HandleOut_WrapCounter++;

                                        exception_sb.Append(exception_csep + sm.PAL_NO + " " + PalType);
                                        if (exception_csep == "")
                                            exception_csep = ", ";

                                        stock_row = GetStockRow(sm.PRODUCT_CODE);

                                        if (stock_row != null)
                                        {
                                            string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_HandleOut, UnitTypeID_Carton);

                                            if (ActionChargeCode != null)
                                            {
                                                GotOne = true;
                                                ActionRateCodeStat arc_stat = null;
                                                if (DictActionRateCodeStat.ContainsKey(ActionChargeCode))
                                                {
                                                    arc_stat = DictActionRateCodeStat[ActionChargeCode];
                                                }
                                                else
                                                {
                                                    arc_stat = new ActionRateCodeStat(ActionTypeID_HandleOut, UnitTypeID_Carton, ActionChargeCode, sm.PRODUCT_CODE);

                                                    DictActionRateCodeStat.Add(ActionChargeCode, arc_stat);
                                                }

                                                qty = sm.MOVE_QTY.HasValue ? sm.MOVE_QTY.Value : 0;
                                                qty_as_int = Convert.ToInt32(qty);
                                                arc_stat.Quantity += qty_as_int;
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        if (GotOne)
                        {
                            // Insert wrong way around so it comes out right way
                            exception_sb.Insert(0, "Head Type = " + TargetPalletType + " ");
                            exception_sb.Insert(0, "pallet type changed; carton handling applied. Please check wrap quantity is correct ");
                            ListExceptionNotes.Add(exception_sb.ToString());
                        }
                    }
                }

                #endregion

            }

            return rtnVal;
        }

        private string SetPalletType(string originalType)
        {
            // Some types should be considered the same...
            switch (originalType)
            {
                case "OC":
                    return "C";
                    break;
                case "PU":
                case "PW":
                    return "COP";
                    break;
                default:
                    return originalType;
            }

        }

        List<string> ListPalNo_LoadedOut;
        public void Preprocess_LoadOut()
        {
            if (ListPallet_LoadedOutOnOtherOrder == null)
                ListPallet_LoadedOutOnOtherOrder = new List<string>();

            if (ListPallet_FromOtherOrder == null)
                ListPallet_FromOtherOrder = new List<string>();


            if (Zone_IsPalletLoadOut)
            {
                ListPalNo_LoadedOut = new List<string>();

                // Count pallets loadedd out

                // stock.move records can list a pal no more than once so only process uniques

                if (ListPallet_LoadedOutOnOtherOrder == null)
                    ListPallet_LoadedOutOnOtherOrder = new List<string>();

                if (ListPallet_FromOtherOrder == null)
                    ListPallet_FromOtherOrder = new List<string>();

                foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                {
                    if (sm.MOVE_TYPE == "TR.LOAD")
                    {
                        // Check to see if this pallet was loaded out on another order
                        if (ListPallet_LoadedOutOnOtherOrder.Contains(sm.PAL_NO))
                        {
                            ListTransactionNotes.Add("Pallet " + sm.PAL_NO + " loaded out on another order, no wraps or load outs applied to this order");
                        }
                        else
                        {
                            if (!ListPalNo_LoadedOut.Contains(sm.PAL_NO))
                            {
                                ListPalNo_LoadedOut.Add(sm.PAL_NO);
                                LO_Pallet.Total_PalletCount++;
                            }
                        }
                    }
                }
            }
        }

        public bool Process_LoadOut()
        {

            WrapOut_Pal = 0;
            NewPallet_Out = 0;

            if (Zone_IsPalletLoadOut)
            {
                WrapOut_Pal = LO_Pallet.Total_PalletCount - Pick_FullPalletCount;

                // Wrap out may change for loose cartons, so newpallet used for liners, caps
                NewPallet_Out = WrapOut_Pal;

                if (WrapOut_Pal == 0)
                {
                    // Check to see if we have loose carton picks; if so, we'll need another wrap as cartons added to another pallet
                    if (Pick_OnlyCartonCount > 0)
                    {
                        // Unlerss we loaded out on another order...
                        if (ListPallet_LoadedOutOnOtherOrder.Count > 0)
                        {
                            // Do not add 1..
                        }
                        else
                        {
                            // We've got a list of TR.LOAD - so if other order had say 2 pallets TR.LOAD, with 3 pallets DESP.MERGE then that means
                            // got loaded onto 2 pallets; so add 2 wraps. 

                            if (ListPallet_FromOtherOrder.Count > 0)
                            {
                                WrapOut_Pal += ListPallet_FromOtherOrder.Count;
                                ListTransactionNotes.Add("Cartons from another order merged to this order; wrap added");
                            }
                            else
                            {
                                // Assume loose cartons went onto one pallet
                                WrapOut_Pal += 1;
                            }
                        }
                    }

                    // if still zero, then check for cartons from other orders
                    // Assume goes on one pallet
                    // If we've had cartons moved to another order then this check doesn't apply because we've caught the other pallet
                    // in our processing

                    if (ListPallet_LoadedOutOnOtherOrder.Count == 0 && WrapOut_Pal == 0 && ListPallet_FromOtherOrder.Count > 0)
                    {
                        WrapOut_Pal += 1;
                    }
                }
                WrapOut_Pal += HandleOut_WrapCounter;

                #region Chep / Loscam / Cti Pallet count for delay 

                // Pallet count we take from STOCK_MOVE with MOVE_TYPE of TR.LOAD, with a unique list of pallet numbers
                // Pallet type we take from Pick head

                string Head_PalletType = null;
                if (!string.IsNullOrEmpty(PickHeadDW.PAL_TYPE_ENTERED))
                    Head_PalletType = PickHeadDW.PAL_TYPE_ENTERED.Trim();

                if (Head_PalletType == null)
                {
                    // Try and determine from the first pallet that has a type tht's Chep or Loscam
                    foreach (WBM_PALLET_DW_ASATINSERT WPDAI in ListPalletAsInsert)
                    {
                        if (!string.IsNullOrEmpty(WPDAI.PAL_TYPE))
                        {
                            string thisPalType = SetPalletType(WPDAI.PAL_TYPE.Trim());
                            if (thisPalType == "C" || thisPalType == "L")
                            {
                                // Got one...
                                Head_PalletType = thisPalType;
                                break;
                            }
                        }
                    }

                    // If we're here means we didn't find a chep/loscam yet..

                    foreach (PALLET_R_DW prdw in ListPalletR)
                    {
                        if (!string.IsNullOrEmpty(prdw.PAL_TYPE))
                        {
                            string thisPalType = SetPalletType(prdw.PAL_TYPE.Trim());
                            if (thisPalType == "C" || thisPalType == "L")
                            {
                                // Got one...
                                Head_PalletType = thisPalType;
                                break;
                            }
                        }
                    }
                }
                else
                    Head_PalletType = SetPalletType(Head_PalletType); 

                if (string.IsNullOrEmpty(Head_PalletType))
                {
                    // Cannot determine pallet type
                    ListExceptionNotes.Add("Could not determine pallet type. Please check pallet delay days");
                }
                else
                {
                    switch (Head_PalletType)
                    {
                        case "C":
                            LO_Pallet.CTI_Count += ListPalNo_LoadedOut.Count;
                            break;
                        case "L":
                            LO_Pallet.Loscam_Count += ListPalNo_LoadedOut.Count;
                            break;
                        case "P":
                            LO_Pallet.CTI_Count += ListPalNo_LoadedOut.Count;
                            break;
                    }

                }

                #endregion

                // Old code not used due to change in process
                #region Old Code
                /*
                List<string> ListPalNo_NotFound = new List<string>();

                int Head_Count = 0;
                Int32.TryParse(PickHeadDW.PAL_TYPE_COUNTED, out Head_Count);

                //string Head_PalletType = null;
                //if (!string.IsNullOrEmpty(PickHeadDW.PAL_TYPE_ENTERED))
                //    Head_PalletType = PickHeadDW.PAL_TYPE_ENTERED.Trim();

                if (LO_Pallet.Total_PalletCount == Head_Count)
                {
                    // We will use the type specified in pick head
                    switch (Head_PalletType)
                    {
                        case "C":
                            LO_Pallet.CTI_Count += Head_Count;
                            break;
                        case "L":
                            LO_Pallet.Loscam_Count += Head_Count;
                            break;
                        case "P":
                            LO_Pallet.CTI_Count += Head_Count;
                            break;
                    }
                }
                else
                {
                    // We've got a difference between the head count and list of tr.load from stock.move
                    // Count up the pallets and use that.. unless pallets not found
                    foreach (string PalNo in ListPalNo_LoadedOut)
                    {
                        WBM_PALLET_DW_ASATINSERT WPDAI = ListPalletAsInsert.FirstOrDefault(r => r.PAL_NO == PalNo);
                        if (WPDAI != null)
                        {
                            switch (WPDAI.PAL_TYPE)
                            {
                                case "C":
                                    LO_Pallet.CTI_Count++;
                                    break;
                                case "L":
                                    LO_Pallet.Loscam_Count++;
                                    break;
                                case "P":
                                    LO_Pallet.CTI_Count++;
                                    break;
                            }
                        }
                        else
                        {
                            if (!ListPalNo_NotFound.Contains(PalNo))
                            {
                                ListPalNo_NotFound.Add(PalNo);
                            }
                        }
                    }

                    if (ListPalNo_NotFound.Count > 0)
                    {
                        // We loaded out pallet(s) but don't know what type it is.
                        StringBuilder sb = new StringBuilder();
                        sb.Append("Pallet numbers not found; could not determine type of pallet. Please check for delay hire : ");
                        string csep = "";
                        foreach (string PalNo in ListPalNo_NotFound)
                        {
                            sb.Append(csep + PalNo);
                            if (csep == "")
                                csep = ", ";
                        }

                        sb.Append(" Head count = " + Head_Count.ToString() + ", " + Head_PalletType);
                        ListExceptionNotes.Add(sb.ToString());
                    }
                }
                */
                #endregion
            }

            #region Connote label charge
            if (Zone_IsCartonConsolidation || Zone_IsCartonLoadOut)
            {
                if (Pick_SubractCartonCount > 0)
                {
                    // Subtract, and then add 1 on the assumption that all items go in the same box
                    ConnoteLabelCount = Convert.ToInt32(Pick_TotalCartonCount - Pick_SubractCartonCount + 1);
                }
                else
                    ConnoteLabelCount = Convert.ToInt32(Pick_TotalCartonCount);
            }
            else
            {
                // Pallets

                if (ListPallet_LoadedOutOnOtherOrder.Count > 0)
                {
                    // Do not process; will be handled by other order
                    // This assumes pallet load out; if both orders are in cartonm zones then
                    // this order charged as per above. If for some reason other order is carton load out but not
                    // carton zone - ie, in this section of code, we will likely under charge.
                }
                else
                {

                    if (LO_Pallet.Total_PalletCount > 0)
                        ConnoteLabelCount = LO_Pallet.Total_PalletCount;
                    else
                    {
                        if (Pick_SubractCartonCount > 0)
                        {
                            // Subtract, and then add 1 on the assumption that all items go in the same box
                            ConnoteLabelCount = Convert.ToInt32(Pick_TotalCartonCount - Pick_SubractCartonCount + 1);
                        }
                        else
                            ConnoteLabelCount = Convert.ToInt32(Pick_TotalCartonCount);
                    }
                }
            }
            #endregion

            // If this order was merged to another, do not calcuate any load out charges.

            if (ListPallet_LoadedOutOnOtherOrder.Count > 0)
                return true;
            else
                return CalculateLoadOut();
        }

        private bool CalculateLoadOut()
        {
            if (Zone_IsCartonConsolidation)
            {
                // Do not generate load out charges
            }
            else
            {
                Stock.dbRow stock_row = null;
                Decimal qty = 0;
                Boolean IsLoadOut = false;
                int this_unitTypeID = 0;

                if (Zone_IsPalletLoadOut && LO_Pallet.Total_PalletCount > 0)
                {
                    this_unitTypeID = UnitTypeID_Pallet;
                    // get the action rate code of a default stock category and 0 dimensions
                    stock_row = new Stock.dbRow
                    {
                        StockRateCategoryID = 0,
                        Length = 0,
                        Width = 0
                    };
                    string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_LoadOut, UnitTypeID_Pallet);
                    ActionRateCodeStat arc_stat = null;
                    if (DictActionRateCodeStat.ContainsKey(ActionChargeCode))
                    {
                        arc_stat = DictActionRateCodeStat[ActionChargeCode];
                    }
                    else
                    {
                        arc_stat = new ActionRateCodeStat(ActionTypeID_LoadOut, this_unitTypeID, ActionChargeCode, "");
                        DictActionRateCodeStat.Add(ActionChargeCode, arc_stat);
                    }
                    arc_stat.Quantity += LO_Pallet.Total_PalletCount;
                }
                else
                {
                    // Assume carton load out, non-consolidation
                    this_unitTypeID = UnitTypeID_Carton;
                    foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                    {
                        #region Calculate Handle out charges

                        IsLoadOut = false;

                        switch (sm.MOVE_TYPE)
                        {
                            case "FULL.PICK":
                                IsLoadOut = true;
                                break;
                            case "PART.PCK":
                                IsLoadOut = true;
                                break;
                            default:
                                // Is not a pick
                                break;
                        }

                        if (IsLoadOut)
                        {
                            stock_row = GetStockRow(sm.PRODUCT_CODE);
                            // need to check if it is a carton pick with an exact multiple of a pick layer since then we charge layer
                            if (sm.MOVE_QTY.HasValue && sm.MOVE_QTY.Value > 0 && stock_row.LayerPickEligible && sm.MOVE_QTY.Value % stock_row.ItemsPerLayer == 0)
                                this_unitTypeID = UnitTypeID_Layer;
                            else
                                this_unitTypeID = UnitTypeID_Carton;

                            // Count MOVE.QTY grouped on ActionChargeCode
                            if (stock_row != null)
                            {
                                string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_LoadOut, this_unitTypeID);

                                if (ActionChargeCode != null)
                                {
                                    ActionRateCodeStat arc_stat = null;
                                    if (DictActionRateCodeStat.ContainsKey(ActionChargeCode))
                                    {
                                        arc_stat = DictActionRateCodeStat[ActionChargeCode];
                                    }
                                    else
                                    {
                                        arc_stat = new ActionRateCodeStat(ActionTypeID_LoadOut, this_unitTypeID, ActionChargeCode, "");
                                        DictActionRateCodeStat.Add(ActionChargeCode, arc_stat);
                                    }
                                    qty = sm.MOVE_QTY.HasValue ? sm.MOVE_QTY.Value : 0;
                                    arc_stat.Quantity += Convert.ToInt32(qty);
                                }
                                else
                                {
                                    failedErrorMessage = "OrderDataHolder Calculate Handle Out Zone Processing: No Action Charge Code was found for load out stock row: " + sm.PRODUCT_CODE + ", " + sm.MOVE_TYPE + ", " + PaperlessOrderNumber;
                                    logger.Error(failedErrorMessage);
                                    return false;
                                }
                            }
                            else
                            {
                                failedErrorMessage = "OrderDataHolder Calculate Handle Out Zone Processing: No load out stock row was found: " + sm.PRODUCT_CODE + ", " + sm.MOVE_TYPE + ", " + PaperlessOrderNumber;
                                logger.Error(failedErrorMessage);
                                return false;
                            }
                        }
                        #endregion
                    }

                }
            }
            return true;
        }

        #endregion

        private Stock.dbRow GetStockRow(string Product_Code)
        {
            Stock.dbRow found_row = null;
            if (ListStock != null)
            {
                foreach (Stock.dbRow s in ListStock)
                {
                    if (s.ProductCode == Product_Code)
                    {
                        found_row = s;
                        break;
                    }
                }
            }
            return found_row;
        }

        private string GetActionChargeCode(Stock.dbRow stock_row, int ActionTypeID, int UnitTypeID)
        {
            List<ActionRateCode.dbRow> ListPotentialMatches = new List<ActionRateCode.dbRow>();

            string ActionChargeCode = null;
            if (stock_row != null)
            {
                ActionRateCode.dbRow found_row = null;
                Boolean DisqualifyRule = false;
                foreach (ActionRateCode.dbRow arc in ListActionRateCode)
                {
                    // Non negotiable rules
                    if (arc.ActionTypeID != ActionTypeID)
                        continue;

                    if (arc.UnitTypeID != UnitTypeID)
                        continue;

                    if (arc.IsPriority.HasValue && arc.IsPriority.Value != Calculated_IsPriority)
                        continue;

                    if (arc.SiteID > 0 && arc.SiteID != SiteID)
                        continue;

                    //--

                    if (arc.StockRateCategoryID > 0 && arc.StockRateCategoryID != stock_row.StockRateCategoryID)
                        continue;

                    if (arc.LengthBreak > 0 && arc.LengthBreak < stock_row.Length)
                        continue;

                    if (arc.WeightBreak > 0 && arc.WeightBreak < stock_row.Weight)
                        continue;

                    ListPotentialMatches.Add(arc);
                }

                if (ListPotentialMatches.Count > 0)
                {
                    if (ListPotentialMatches.Count == 1)
                        found_row = ListPotentialMatches[0];
                    else
                    {
                        found_row = ChooseActionChargeCode(ListPotentialMatches);
                    }
                }
                if (found_row != null)
                {
                    ActionChargeCode = found_row.RateCollectionRateChargeCode;
                }
            }
            return ActionChargeCode;
        }

        private ActionRateCode.dbRow ChooseActionChargeCode(List<ActionRateCode.dbRow> ListPotentialMatches)
        {
            ActionRateCode.dbRow found_row = null;

            if (ListPotentialMatches != null)
            {
                // Heirachy
                found_row = ListPotentialMatches.Where(arc => arc.StockRateCategoryID > 0 && arc.SiteID > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.StockRateCategoryID > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.SiteID > 0 && arc.LengthBreak > 0 && arc.WeightBreak > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.SiteID > 0 && arc.LengthBreak > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.SiteID > 0 && arc.WeightBreak > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.LengthBreak > 0 && arc.WeightBreak > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.LengthBreak > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.WeightBreak > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                found_row = ListPotentialMatches.Where(arc => arc.SiteID > 0).FirstOrDefault();
                if (found_row != null)
                    return found_row;

                // If we're here then just return the first row
                return ListPotentialMatches[0];
            }
            else
                return null;

        }

        private ChargeDetails GetRateCollectionRateCodeIDRateChargeCodeDescription(int RateFunctionID, string RateChargeCode = null)
        {
            RateCollection.dbRow rc;

            if (RateFunctionID > 0)
                rc = ListRateCollection.FirstOrDefault(r => r.RateFunctionID == RateFunctionID);
            else
                rc = ListRateCollection.FirstOrDefault(r => r.RateChargeCode == RateChargeCode);

            if (rc != null)
                return new ChargeDetails(rc.RateCodeID, rc.RateChargeCode, rc.Description);
            else
            {
                if (RateFunctionID > 0)
                    return new ChargeDetails(0, "Not Found: " + RateFunctionID.ToString(), "Not Found: " + RateFunctionID.ToString());
                else
                    return new ChargeDetails(0, "Not Found: " + RateChargeCode, "Not Found: " + RateChargeCode);

            }
        }

        public Result<string> GetPalletType(string PalletNumber)
        {
            WBM_PALLET_DW_ASATINSERT wpdai = ListPalletAsInsert.FirstOrDefault(r => r.PAL_NO == PalletNumber);

            if (wpdai != null)
            {
                return Result.Success(wpdai.PAL_TYPE);
            }
            else
            {
                PALLET_R_DW prdw = ListPalletR.FirstOrDefault(r => r.PAL_NO == PalletNumber);
                if (prdw != null)
                {
                    return Result.Success<string>(prdw.PAL_TYPE);
                }
            }

            return Result.Failure<string>("No Pallet Type Found");


        }


        #region CustomOptions
        private void ProcessCustomOptions()
        {
            if (ListCustomOptions != null && ListCustomOptions.Count > 0)
            {
                foreach (CustomOptions.dbRow coRow in ListCustomOptions)
                {
                    if (coRow.SiteID.HasValue)
                    {
                        if (coRow.SiteID.Value != SiteID)
                        {
                            // THis row not applicable
                            continue;
                        }
                    }

                    switch (coRow.PublicID)
                    {
                        case "PAL_LINER_EXTRA":
                            if (CanCharge_Liner)
                                CUSTOM_OPTION_PAL_LINER(coRow);
                            break;
                        case "WRAP_OUT_EXTRA":
                            if (CanCharge_Wrap)
                                CUSTOM_OPTION_WRAP_OUT(coRow);
                            break;
                        case "STRAP_OUT_EXTRA":
                            CUSTOM_OPTION_STRAPOUT_CADDR(coRow);
                            break;
                        case "SECTAPE_PAL_CADDR":
                            CUSTOM_OPTION_SECTAPE_CADDR(coRow);
                            break;
                        case "INTERSTATE_LABEL_CONNOTE":
                            CUSTOM_OPTION_INTERSTATE_LABEL_CONNOTE(coRow);
                            break;
                        case "PLASTIC_PALLET_OUT":
                            CUSTOM_OPTION_PLASTIC_PALLET_OUT(coRow);
                                break;

                    }
                }
            }
        }
        private void CUSTOM_OPTION_PAL_LINER(CustomOptions.dbRow coRow)
        {
            // if a pallet contains specific products then we may need to charge additional liuers
            // This is done by a separate stock rate category for the stock
            // int_1 contains the stock rate category ID
            // int_2 is the extra quantity of liners

            // PICK DETAIL has a source pallet number and a destination number. Ie if we pick a pallet from reserve
            // it should be the same

            // if we pick loose they go onto a new pallet. 

            // So we want to look at lines where the product code is one of our specific products and then, 
            // if the destination pallet nuumber is different. IF so, add the pallet number to a unique list
            // Count the unique list...


            if (WrapOut_Pal > 0)
            {
                int StockRateCategoryID = 0;
                if (coRow.int_1.HasValue)
                    StockRateCategoryID = coRow.int_1.Value;

                int LinerQuantityPerPallet = 0;
                if (coRow.int_2.HasValue)
                    LinerQuantityPerPallet = coRow.int_2.Value;

                List<string> ListTargetPAL_NO = new List<string>();

                wbm_common.DataObjects.Stock.dbRow stock_row;

                foreach (PICK_DETAIL_DW detRow in ListPickDetailDW)
                {
                    stock_row = ListStock.FirstOrDefault(y => y.ProductCode == detRow.PROD_NO);

                    if (stock_row != null)
                    {
                        if (stock_row.StockRateCategoryID == StockRateCategoryID)
                        {
                            // Match ! 
                            if (detRow.PAL_NO_PICKED != detRow.PAL_NO)
                            {
                                if (!ListTargetPAL_NO.Contains(detRow.PAL_NO))
                                {
                                    ListTargetPAL_NO.Add(detRow.PAL_NO);
                                }
                            }
                        }
                    }
                }

                if (ListTargetPAL_NO.Count > 0)
                {
                    int QtyToCharge = ListTargetPAL_NO.Count;

                    if (QtyToCharge > WrapOut_Pal)
                        QtyToCharge = WrapOut_Pal;

                    CreateTransactionDetailPreProcess(53, "Each", QtyToCharge * LinerQuantityPerPallet);
                }
            }
        }

        private void CUSTOM_OPTION_WRAP_OUT(CustomOptions.dbRow coRow)
        {
            // Please read notes on pal liner above

            // However full pallet picks also need an extra wrap.

            // Paperless data is not consistent.
            // Lets fist look at STOCK_MOVE for Full picks of matching product; if so,
            // these get a wrap.

            // We will then look at pick detail looking for part picks but need to ensure the 
            // pallet number picked from is not the same as one of our full pick pallets


            int FullPick_Pallet = 0;
            int PartPick_Count = 0;

            int StockRateCategoryID = 0;
            if (coRow.int_1.HasValue)
                StockRateCategoryID = coRow.int_1.Value;

            int WrapQuantityPerPallet = 0;
            if (coRow.int_2.HasValue)
                WrapQuantityPerPallet = coRow.int_2.Value;

            List<string> ListFullPick_PAL_NO = new List<string>();

            wbm_common.DataObjects.Stock.dbRow stock_row;

            foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
            {
                if (sm.MOVE_TYPE == "FULL.PICK")
                {
                    stock_row = ListStock.FirstOrDefault(y => y.ProductCode == sm.PRODUCT_CODE);

                    if (stock_row != null)
                    {
                        if (stock_row.StockRateCategoryID == StockRateCategoryID)
                        {
                            // Match ! 
                            FullPick_Pallet++;
                            ListFullPick_PAL_NO.Add(sm.PAL_NO);
                        }
                    }
                }
            }

            foreach (PICK_DETAIL_DW detRow in ListPickDetailDW)
            {
                stock_row = ListStock.FirstOrDefault(y => y.ProductCode == detRow.PROD_NO);

                if (stock_row != null)
                {
                    if (stock_row.StockRateCategoryID == StockRateCategoryID)
                    {
                        // Match !

                        if (!ListFullPick_PAL_NO.Contains(detRow.PAL_NO_PICKED))
                        {
                            // We have not picked from a full pick pallet

                            // We don't know how many pallets would be made with part pick of this type
                            // We will assume 1.

                            // We can stop processing because won't be more than one

                            PartPick_Count = 1;
                            break;
                        }
                    }
                }
            }

            int QtyToCharge = FullPick_Pallet + PartPick_Count;

            if (QtyToCharge > 0)
            {
                CreateTransactionDetailPreProcess(26, "Each", QtyToCharge * WrapQuantityPerPallet);
            }
        }

        private void CUSTOM_OPTION_STRAPOUT_CADDR(CustomOptions.dbRow coRow)
        {
            // If the order customer number is string_1 then we apply a strap to every pallet
            // Quantity is int_1

            if (coRow.string_1 != null && coRow.int_1.HasValue && coRow.int_1.Value > 0)
            {
                if (PickHeadDW.CUST_NO.Trim() == coRow.string_1)
                {
                    // We've matched customer, now need to get number of pallets
                    int LoadOutPalletCount = 0;
                    foreach (ActionRateCodeStat arc_stat in DictActionRateCodeStat.Values)
                    {
                        if (arc_stat.ActionTypeID == ActionTypeID_LoadOut && arc_stat.UnitTypeID == UnitTypeID_Pallet)
                        {
                            LoadOutPalletCount++;
                        }
                    }
                    if (LoadOutPalletCount > 0)
                        CreateTransactionDetailPreProcess(51, "Each", (coRow.int_1.Value * LoadOutPalletCount));
                }
            }
        }

        private void CUSTOM_OPTION_SECTAPE_CADDR(CustomOptions.dbRow coRow)
        {
            // If the order customer number is string_1 then we apply a security wrap to every pallet
            // Quantity is int_1

            if (coRow.string_1 != null && coRow.int_1.HasValue && coRow.int_1.Value > 0)
            {
                if (PickHeadDW.CUST_NO.Trim() == coRow.string_1)
                {
                    // We've matched customer, now need to get number of pallets

                    if (LO_Pallet.Total_PalletCount > 0)
                        CreateTransactionDetailPreProcess(58, "Each", (coRow.int_1.Value * LO_Pallet.Total_PalletCount));
                }
            }
        }

        private void CUSTOM_OPTION_INTERSTATE_LABEL_CONNOTE(CustomOptions.dbRow coRow)
        {
            // If postcode is outside the bounds of int1, int2; then apply additional label fee 
            // for every load out - pallet or cartons
            // 
            // If no connote fee already applied, then apply the one stated in string1


            // Code for labels no longer requiredf - email John Perkins 7:52am 24th November 2026

            // Left here in case somethine similar needed in future


            int ReceiverPostCode = 0;
            if (!String.IsNullOrEmpty(PickHeadDW.CUST_PCODE))
            {
                Int32.TryParse(PickHeadDW.CUST_PCODE, out ReceiverPostCode);
            }

            if (ReceiverPostCode > 0)
            {
                if (ReceiverPostCode < coRow.int_1.Value || ReceiverPostCode > coRow.int_2.Value)
                {
                    // this is interstate
                    // This is for the additional labels created by owner arranging own transport
                    if (ConnoteLabelCount > 0 && CanCharge_LabelOut)
                    {
                        // CreateTransactionDetailPreProcess(35, "Each", ConnoteLabelCount);
                    }

                    if (!string.IsNullOrEmpty(coRow.string_1))
                    {
                        // This is the connote fee to try and charge; however one may have been charged already
                        if (!string.IsNullOrWhiteSpace(ConnoteFeeChargeCode) && ConnoteFeeChargeCode != "NOCHARGE")
                        {
                            // We've already charged a fee 
                        }
                        else
                        {
                            // Charge connote fee - however if we have a setting on the customer's address use that instead
                            string ConnoteChargeCode = coRow.string_1;

                            if (!string.IsNullOrEmpty(CustomerAddress_ConnoteFeeChargeCode))
                            {
                                ConnoteChargeCode = CustomerAddress_ConnoteFeeChargeCode;
                            }

                            if (ConnoteChargeCode != "NOCHARGE")
                                CreateTransactionDetailPreProcess(36, ConnoteChargeCode, "Each", 1);

                        }
                    }
                }
            }


        }

        private void CUSTOM_OPTION_PLASTIC_PALLET_OUT(CustomOptions.dbRow coRow)
        {
            /*
            If the order customer number is string_1 then this customer requires plastic pallets
            this means:
            
            Handling out fees for cartons on full pallets to plastic
            Wrap for full pallets
            purchase fee for plastic pallet

            For loose picks we only charge for the purchase of plastic pallet as we assume 
            order got picked on the plastic pallet

            */
           

            if (coRow.string_1 != null)
            {
                Boolean GotOne = false;
                Boolean ChargeHandling = true;

                if (PickHeadDW.CUST_NO.Trim() == coRow.string_1)
                {
                    // We've matched customer, now need to get number of pallets

                    // Plastic pallet issue
                    if (LO_Pallet.Total_PalletCount > 0)
                    {
                        CreateTransactionDetailPreProcess(59, "Each", LO_Pallet.Total_PalletCount);
                        GotOne = true;
                    }

                    int MovedFullPalletCount = Pick_FullPalletCount - PalletTypeChangedCount;

                    // wraps for full pallets
                    if (MovedFullPalletCount > 0)
                    {
                        if (Pick_OnlyCartonCount > 0)
                        {
                            // We've picked loose cartons
                            // There is code previously that detects if loose cartons were placed on a full pick pallet
                            // Therefore needing a wrap
                            // We don't want to double charge.

                            if (Pick_FullPalletCount == LO_Pallet.Total_PalletCount)
                            {
                                // Yep, don't charge a wrap
                            }
                            else
                            {
                                // Did we already calculate a charge for a different pallet type ?
                                CreateTransactionDetailPreProcess(26, "Each", MovedFullPalletCount);
                            }
                        }
                        else
                        {
                            // We've got at least 1 full pallet pick that's not been moved previously
                            CreateTransactionDetailPreProcess(26, "Each", MovedFullPalletCount);
                        }
                        GotOne = true;
                    }
                    else
                        ChargeHandling = false;

                    // Carton handing for moving from reserve pallet to plastic

                    if (ChargeHandling)
                    {
                        Stock.dbRow stock_row = null;
                        Dictionary<string, ActionRateCodeStat> DictCustomActionRateCodeStat = new Dictionary<string, ActionRateCodeStat>();
                        Decimal qty = 0;
                        int qty_as_int = 0;

                        foreach (STOCK_MOVE_DW sm in ListStockMoveDW)
                        {
                            if (sm.MOVE_TYPE == "FULL.PICK")
                            {
                                // We have a pallet that's picked but not in load; these cartons got handled

                                stock_row = GetStockRow(sm.PRODUCT_CODE);

                                if (stock_row != null)
                                {
                                    string ActionChargeCode = GetActionChargeCode(stock_row, ActionTypeID_HandleOut, UnitTypeID_Carton);

                                    if (ActionChargeCode != null)
                                    {
                                        ActionRateCodeStat arc_stat = null;
                                        if (DictCustomActionRateCodeStat.ContainsKey(ActionChargeCode))
                                        {
                                            arc_stat = DictCustomActionRateCodeStat[ActionChargeCode];
                                        }
                                        else
                                        {
                                            arc_stat = new ActionRateCodeStat(ActionTypeID_HandleOut, UnitTypeID_Carton, ActionChargeCode, sm.PRODUCT_CODE);

                                            DictCustomActionRateCodeStat.Add(ActionChargeCode, arc_stat);
                                        }

                                        qty = sm.MOVE_QTY.HasValue ? sm.MOVE_QTY.Value : 0;
                                        qty_as_int = Convert.ToInt32(qty);
                                        arc_stat.Quantity += qty_as_int;
                                    }
                                }
                                else
                                {
                                    // No stock row ?
                                }
                            }
                        }
                        if (DictCustomActionRateCodeStat.Values.Count > 0)
                        {
                            GotOne = true;
                            foreach (ActionRateCodeStat arc_stat in DictCustomActionRateCodeStat.Values)
                            {
                                CreateTransactionDetailPreProcess(arc_stat.RateFunctionID, arc_stat.ActionChargeCode, "Each", arc_stat.Quantity);
                            }
                        }

                        if (GotOne)
                        {
                            ListTransactionNotes.Add("Customer " + coRow.string_1 + " requires plastic pallets - purchase, wraps and carton handling may apply");
                        }
                    }
                }
            }
        }


        #endregion

    }
}
