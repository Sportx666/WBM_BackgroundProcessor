using Microsoft.EntityFrameworkCore;
using WBM_BackgroundProcessor.Models;using wbm_common.NonDatabaseObjects;
using WBM_BackgroundProcessor.Models.Paperless_DB;

namespace WBM_BackgroundProcessor.Paperless_DB
{
    public partial class PaperlessDatabase
    {

        public async Task<Result<List<PALLET_R_DW>>> PALLET_R_ListByListPalNo(List<string> ListPALNO, string Site)
        {
            try
            {
                List<PALLET_R_DW> listpallet = null;
                if (ListPALNO.Count() > 0)
                    listpallet = await _dbContext.PALLET_R_DW.AsNoTracking().Where(x => ListPALNO.Contains(x.PAL_NO) && x.SITE_NO == Site).ToListAsync();

                if (listpallet == null)
                    return Result.Success<List<PALLET_R_DW>>(new List<PALLET_R_DW>());
                else
                    return Result.Success<List<PALLET_R_DW>>(listpallet);
            }
            catch (Exception ex)
            {
                logger.Error("PALLET_R_DW_ListByListPALNO - " + String.Join(",", ListPALNO) + ": " + ex);
                return Result.Exception<List<PALLET_R_DW>>("Internal Exception occured");
            }
        }
    }
}
