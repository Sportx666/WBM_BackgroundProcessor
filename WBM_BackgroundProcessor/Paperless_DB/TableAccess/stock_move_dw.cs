using Microsoft.EntityFrameworkCore;
using WBM_BackgroundProcessor.Models;using wbm_common.NonDatabaseObjects;
using WBM_BackgroundProcessor.Models.Paperless_DB;

namespace WBM_BackgroundProcessor.Paperless_DB
{
    public partial class PaperlessDatabase
    {
        public async Task<Result<List<STOCK_MOVE_DW>>> STOCK_MOVE_DW_ListByInvNoOrOrdNo(string InvNo)
        {
            try
            {
                List<STOCK_MOVE_DW> liststockmove = await _dbContext.STOCK_MOVE_DW.AsNoTracking().Where(x => x.INV_NO.StartsWith(InvNo) || x.ORDERNO.StartsWith(InvNo)).ToListAsync();

                if (liststockmove == null)
                    return Result.Success<List<STOCK_MOVE_DW>>(new List<STOCK_MOVE_DW>());
                else
                {
                    List<STOCK_MOVE_DW> liststockmoveoutput = new List<STOCK_MOVE_DW>();

                    // Possible duplicate rows and rows where site contains .partial
                    // Filter these out

                    //List<string> ListKeyFields = new List<string>();

                    //string CurrentKeyField = null;

                    foreach (STOCK_MOVE_DW sm in liststockmove)
                    {
                        if (!sm.SITE_NO.Contains(".partial"))
                        {
                            //CurrentKeyField = sm.PAL_NO + "-" + sm.MOVE_TYPE + "-" + sm.MOVE_QTY + "-" + sm.ORDERNO + "-" + sm.INV_NO;

                            //if (!ListKeyFields.Contains(CurrentKeyField))
                            {
                            //    ListKeyFields.Add(CurrentKeyField);
                                liststockmoveoutput.Add(sm);
                            }
                        }
                    }
                    return Result.Success<List<STOCK_MOVE_DW>>(liststockmoveoutput);
                }
            }
            catch (Exception ex)
            {
                logger.Error("STOCK_MOVE_DW_ListByKeyIDStartsWith - " + InvNo + ": " + ex);
                return Result.Exception<List<STOCK_MOVE_DW>>("Internal Exception occured");
            }
        }

        public async Task<Result<List<STOCK_MOVE_DW>>> STOCK_MOVE_DW_ListByListPalNo(List<string> ListPalNo)
        {
            try
            {
                List<STOCK_MOVE_DW> liststockmove = await _dbContext.STOCK_MOVE_DW.AsNoTracking().Where(x => ListPalNo.Contains(x.PAL_NO)).ToListAsync();

                if (liststockmove == null)
                    return Result.Success<List<STOCK_MOVE_DW>>(new List<STOCK_MOVE_DW>());
                else
                {
                    List<STOCK_MOVE_DW> liststockmoveoutput = new List<STOCK_MOVE_DW>();

                    // Possible duplicate rows and rows where site contains .partial
                    // Filter these out

                    //List<string> ListKeyFields = new List<string>();

                    //string CurrentKeyField = null;

                    foreach (STOCK_MOVE_DW sm in liststockmove)
                    {
                        if (!sm.SITE_NO.Contains(".partial"))
                        {
                            //CurrentKeyField = sm.PAL_NO + "-" + sm.MOVE_TYPE + "-" + sm.MOVE_QTY + "-" + sm.ORDERNO + "-" + sm.INV_NO;

                            //if (!ListKeyFields.Contains(CurrentKeyField))
                            {
                                //    ListKeyFields.Add(CurrentKeyField);
                                liststockmoveoutput.Add(sm);
                            }
                        }
                    }
                    return Result.Success<List<STOCK_MOVE_DW>>(liststockmoveoutput);
                }
            }
            catch (Exception ex)
            {
                logger.Error("STOCK_MOVE_DW_ListByListPalNo " + ex);
                return Result.Exception<List<STOCK_MOVE_DW>>("Internal Exception occured");
            }
        }

        public async Task<Result<List<STOCK_MOVE_DW>>> STOCK_MOVE_DW_ListTRLOADByListPalNo(List<string> ListPalNo)
        {
            try
            {
                List<STOCK_MOVE_DW> liststockmove = await _dbContext.STOCK_MOVE_DW.AsNoTracking().Where(x => x.MOVE_TYPE == "TR.LOAD" && ListPalNo.Contains(x.PAL_NO)).ToListAsync();

                if (liststockmove == null)
                    return Result.Success<List<STOCK_MOVE_DW>>(new List<STOCK_MOVE_DW>());
                else
                {
                    List<STOCK_MOVE_DW> liststockmoveoutput = new List<STOCK_MOVE_DW>();

                    // Possible duplicate rows and rows where site contains .partial
                    // Filter these out

                    //List<string> ListKeyFields = new List<string>();

                    //string CurrentKeyField = null;

                    foreach (STOCK_MOVE_DW sm in liststockmove)
                    {
                        if (!sm.SITE_NO.Contains(".partial"))
                        {
                            //CurrentKeyField = sm.PAL_NO + "-" + sm.MOVE_TYPE + "-" + sm.MOVE_QTY + "-" + sm.ORDERNO + "-" + sm.INV_NO;

                            //if (!ListKeyFields.Contains(CurrentKeyField))
                            {
                                //    ListKeyFields.Add(CurrentKeyField);
                                liststockmoveoutput.Add(sm);
                            }
                        }
                    }
                    return Result.Success<List<STOCK_MOVE_DW>>(liststockmoveoutput);
                }
            }
            catch (Exception ex)
            {
                logger.Error("STOCK_MOVE_DW_ListByListPalNo " + ex);
                return Result.Exception<List<STOCK_MOVE_DW>>("Internal Exception occured");
            }
        }

    }
}
