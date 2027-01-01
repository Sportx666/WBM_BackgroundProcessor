using Newtonsoft.Json;
using NLog;
using NLog.Web;
using WBM_BackgroundProcessor.Helpers;
using WBM_BackgroundProcessor.Polling.PaperlessPolling;
using wbm_common.DataObjects;
using wbm_common.NonDatabaseObjects;

namespace WBM_BackgroundProcessor.Polling
{
    // Every Monday, creates the storage and pallet hire charges for the week that ended on Sunday. The API does the work, see
    // api/StorageChargeCreate. Weeks that already have charges are left alone, so a restart during the week changes nothing
    public class storageCharge
    {
        public class Poll
        {
            // Leaves time on the Monday morning for the last of Sunday's receipts
            private const int StartHour = 6;

            private static Logger logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

            private readonly CommonAPI CAPI = new CommonAPI();

            // Sites done since the service started, and the week they were done for
            private readonly Dictionary<int, DateTime> DoneWeek = new Dictionary<int, DateTime>();

            // Sites with a customer that couldn't be charged (eg Paperless was down, or Monday's stock on hand isn't loaded yet), and when to try again
            private const int HoursBetweenTries = 1;
            private readonly Dictionary<int, DateTime> TryAgainAt = new Dictionary<int, DateTime>();

            public void ChargeLastWeek()
            {
                ChargeLastWeek(DateTime.Now);
            }

            public void ChargeLastWeek(DateTime Now)
            {
                DateTime ThisMonday = Now.Date.AddDays(-(((int)Now.DayOfWeek + 6) % 7));
                if (Now < ThisMonday.AddHours(StartHour))
                    return;

                DateTime WeekStart = ThisMonday.AddDays(-7);
                if (DoneWeek.Count > 0 && DoneWeek.Values.All(x => x == WeekStart))
                    return;

                string response = CAPI.FetchFromAPIWithKeyID(JsonConvert.SerializeObject(new StorageLookup.Search { SearchMode = StorageLookup.Search.SearchModeType.AllRecords }),
                    "StorageLookupSearch");
                if (response == null)
                {
                    logger.Error("storageCharge StorageLookupSearch returned nothing, will try again");
                    return;
                }

                foreach (int SiteID in JsonConvert.DeserializeObject<List<StorageLookup.dbRow>>(response).Where(x => !x.DeletedFlag).Select(x => x.SiteID).Distinct())
                {
                    if (DoneWeek.TryGetValue(SiteID, out DateTime Done) && Done == WeekStart)
                        continue;
                    if (TryAgainAt.TryGetValue(SiteID, out DateTime NextTry) && Now < NextTry)
                        continue;

                    // Tried again until it works
                    DoneWeek[SiteID] = DateTime.MinValue;
                    if (ChargeSite(SiteID, WeekStart, Now))
                        DoneWeek[SiteID] = WeekStart;
                }
            }

            private Boolean ChargeSite(int SiteID, DateTime WeekStart, DateTime Now)
            {
                StorageRun Run = new StorageRun
                {
                    SiteID = SiteID,
                    DateFrom = WeekStart,
                    DateTo = WeekStart.AddDays(6),
                    OnlyIfNotCharged = true,
                    CalledFrom = GS.selfName,
                    ChangedTime = DateTime.Now
                };

                string response = CAPI.FetchFromAPIWithKeyID(JsonConvert.SerializeObject(Run), "StorageChargeCreate");
                if (response == null)
                {
                    logger.Error("storageCharge SiteID " + SiteID + " week " + WeekStart.ToString("dd/MM/yyyy") + " failed, will try again");
                    return false;
                }

                List<StorageRunResult> ListResult = JsonConvert.DeserializeObject<List<StorageRunResult>>(response);
                logger.Info("storageCharge SiteID " + SiteID + " week " + WeekStart.ToString("dd/MM/yyyy") + ": "
                    + string.Join(", ", ListResult.GroupBy(x => x.Status).OrderBy(x => x.Key).Select(x => x.Count() + " " + x.Key)));

                foreach (StorageRunResult Result in ListResult.Where(x => x.OnHold || x.Status >= StorageRunResult.StatusType.NotCharged))
                    logger.Warn("storageCharge " + Result.Site_PublicID + " " + Result.Owner_SourceOwnerID + ": " + Result.Status + ", " + Result.Message);

                // One customer's problem doesn't stop the others. The next try only charges the ones still missing
                if (ListResult.Any(x => x.Status == StorageRunResult.StatusType.NotCharged || x.Status == StorageRunResult.StatusType.Failed))
                {
                    TryAgainAt[SiteID] = Now.AddHours(HoursBetweenTries);
                    return false;
                }
                return true;
            }
        }
    }
}
