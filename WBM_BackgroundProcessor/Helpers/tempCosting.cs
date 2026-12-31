using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WBM_BackgroundProcessor.DataLookups;
using wbm_common.DataObjects;
using wbm_common.NonDatabaseObjects;

namespace WBM_BackgroundProcessor.Helpers
{
    public class tempCosting
    {

        public List<RateCollection.dbRow> ListRateCollection { get; set; }

        public List<RateCode.dbRow> ListRateCode { get; set; }

        public List<TableRate.dbRow> ListTableRate { get; set; }
        public List<FuelLevyRate.dbRow> ListFuelLevy { get; set; }


        private TransactionHeader.dbRow currentHeader;

        private List<TransactionDetail.dbRow> currentListDetail;
        private TransactionDetail.dbRow currentDetail;

        List<TableRate.dbRow> ListTableRateForRate = null;

        DateTime CurrentCostDate;

        int CostQuantity = 0;


        public void ProcessListTrans(ref List<WBM_BackgroundProcessor.Models.Excel.TransExcel.Trans> ListTrans)
        {
            foreach (WBM_BackgroundProcessor.Models.Excel.TransExcel.Trans t in ListTrans)
            {
                currentHeader = t.header;
                currentListDetail = t.ListDetail;
                ListFuelLevy = wbm_api.GetFuelLevyFromOwnerID(currentHeader.OwnerID);

                foreach (TransactionDetail.dbRow detRow in currentListDetail)
                {
                    currentDetail = detRow;
                    ProcessDetail();

                    currentHeader.InvoiceExFuel += currentDetail.ActualCustomerExtended;
                    currentHeader.InvoiceFuel += currentDetail.ActualCustomerFuel;
                    currentHeader.InvoiceExGST = currentHeader.InvoiceExFuel + currentHeader.InvoiceFuel;
                }
            }
        }


        private void ProcessDetail()
        {
            if (currentDetail.RateCodeID == 0)
                return;
            // If we have a ratecode then use that; otherwise RateCodeID is actually RateFunctionID

            RateCode.dbRow RateCodeRow = null;

            RateCodeRow = GetRateCodeRow_ByID(currentDetail.RateCodeID);

            if (RateCodeRow != null)
            {
                ListTableRateForRate = GetTableRate_ByRateCodeID(currentDetail.RateCodeID);
            }

            Decimal minCharge = 0;
            int IncludedUnits = 0;
            Decimal CalculatedCost = 0;
            // not sure where this goes
            Decimal Fuel = 0;

            CurrentCostDate = currentDetail.TransactionDateTime;

            if (RateCodeRow.DateOfChange.HasValue && CurrentCostDate >= RateCodeRow.DateOfChange)
            {
                minCharge = RateCodeRow.NewMinimumCharge;
                IncludedUnits = RateCodeRow.NewIncludedUnits;

                CalculatedCost = RateCodeRow.NewBasic;
            }
            else
            {
                minCharge = RateCodeRow.MinimumCharge;
                IncludedUnits = RateCodeRow.NewIncludedUnits;

                CalculatedCost = RateCodeRow.Basic;
            }

            if (RateCodeRow.ApplyFuelLevy && ListFuelLevy != null) // only use first good one
                foreach (FuelLevyRate.dbRow _currentFuelLevyRate in ListFuelLevy.OrderBy(x => x.DateTo).Where(x => x.DateFrom <= CurrentCostDate && x.DateTo >= CurrentCostDate))
                {
                    Fuel += _currentFuelLevyRate.FuelLevyRate;
                    break;
                }

            currentDetail.CalculatedRate = CalculatedCost;

            CostQuantity = currentDetail.Quantity - IncludedUnits;

            if (CostQuantity > 0)
            {
                Result<Decimal> _table_result = null;

                switch (RateCodeRow.RateType)
                {
                    case 1:
                        // Flat Break point rate
                        _table_result = Calculate_FlatBreakPoint();
                        break;
                    case 2:
                        // Flat per unit rate
                        _table_result = Calculate_FlatPerUnit();
                        break;
                    case 3:
                        // Cumulative break point rate
                        _table_result = Calculate_CumulativeBreakPoint();
                        break;
                    case 4:
                        // Cumulative per unit rate
                        _table_result = Calculate_CumulativePerUnit();
                        break;
                }

                if (_table_result.IsSuccess)
                {
                    CalculatedCost += _table_result.Value;
                }

            }

            if (RateCodeRow.MinimumCharge > 0)
            {
                if (CalculatedCost < minCharge)
                    CalculatedCost = minCharge;
            }

            currentDetail.CalculatedFuel = Math.Round(Fuel / 100 * CalculatedCost, 2);
            if (!currentDetail.Override)
                currentDetail.ActualCustomerFuel = currentDetail.CalculatedFuel;
            currentDetail.ActualCustomerExtended = CalculatedCost;
            currentDetail.ActualCustomerRate = currentDetail.CalculatedRate;
        }

        private RateCode.dbRow GetRateCodeRow_ByID(int ID)
        {
            return ListRateCode.FirstOrDefault(r => r.ID == ID);
        }

        private List<TableRate.dbRow> GetTableRate_ByRateCodeID(int ID)
        {
            return ListTableRate.Where(r => r.RateID == ID).ToList();
        }
        private Result<Decimal> Calculate_FlatBreakPoint()
        {
            TableRate.dbRow tr = ListTableRateForRate.Where(x => x.TableBreak >= CostQuantity).FirstOrDefault();

            if (tr != null)
            {
                if (tr.DateOfChange.HasValue && CurrentCostDate >= tr.DateOfChange.Value)
                {
                    currentDetail.CalculatedRate = tr.NewTableCharge;
                    return Result.Success<Decimal>(tr.NewTableCharge);
                }
                else
                {
                    currentDetail.CalculatedRate = tr.TableCharge;
                    return Result.Success<Decimal>(tr.TableCharge);
                }
            }
            else
                return Result.Failure<Decimal>("Quantity exceeds table break");
        }

        private Result<Decimal> Calculate_FlatPerUnit()
        {
            TableRate.dbRow tr = ListTableRateForRate.Where(x => x.TableBreak >= CostQuantity).FirstOrDefault();

            if (tr != null)
            {
                if (tr.DateOfChange.HasValue && CurrentCostDate >= tr.DateOfChange.Value)
                {
                    currentDetail.CalculatedRate = tr.NewTableCharge;
                    return Result.Success<Decimal>(tr.NewTableCharge * CostQuantity);
                }
                else
                {
                    currentDetail.CalculatedRate = tr.TableCharge;
                    return Result.Success<Decimal>(tr.TableCharge * CostQuantity);
                }

            }
            else
                return Result.Failure<Decimal>("Quantity exceeds table break");
        }

        private Result<Decimal> Calculate_CumulativeBreakPoint()
        {
            Decimal CumulativeCost = 0;
            Decimal currentRate = 0;

            foreach (TableRate.dbRow tr in ListTableRateForRate)
            {
                CumulativeCost += tr.TableCharge;
                currentRate = tr.TableCharge;
                if (tr.TableBreak > CostQuantity)
                {
                    break;
                }
            }

            currentDetail.CalculatedRate = currentRate;

            return Result.Success<Decimal>(CumulativeCost);
        }

        private Result<Decimal> Calculate_CumulativePerUnit()
        {
            Boolean HasZeroUnits = false;

            Decimal CumulativeCost = 0;

            decimal tableCharge;
            decimal tableBreak;
            decimal tableUnits;
            decimal chargedUnits = 0;

            decimal currentRate = 0;

            foreach (TableRate.dbRow tr in ListTableRateForRate)
            {
                if (tr.TableUnits == 0)
                {
                    // Cannot divide by zero
                    HasZeroUnits = true;
                    break;
                }
                else
                {
                    tableBreak = tr.TableBreak;
                    tableUnits = tr.TableUnits;
                    tableCharge = tr.TableCharge;

                    if (tableBreak > CostQuantity)
                        tableBreak = CostQuantity;

                    decimal units = tableBreak - chargedUnits;

                    // This code from S2ME; do we need to have an option for doNotRoundUpRate ?
                    Boolean doNotRoundUpRate = false;

                    currentRate = tableCharge;

                    if (doNotRoundUpRate)
                        CumulativeCost += (units / tableUnits) * tableCharge;
                    else
                        CumulativeCost += Math.Ceiling(units / tableUnits) * tableCharge;
                }
            }

            currentDetail.CalculatedRate = currentRate;

            if (HasZeroUnits)
                return Result.Failure<Decimal>("TableRate contains zero units, cannot calculate cumulative per unit rate");
            else
                return Result.Success<Decimal>(CumulativeCost);
        }
    }

}

