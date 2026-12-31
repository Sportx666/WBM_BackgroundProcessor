using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using WBM_BackgroundProcessor.Paperless_DB;
using Microsoft.Extensions.DependencyInjection;
using WBM_BackgroundProcessor.Helpers;
using WBM_BackgroundProcessor.WBM_DB;

IConfiguration config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables() // holds what must not be in appsettings.json, eg WBMApi__Password
    .Build();

paperlessdbcontext.ConnectionString = config.GetConnectionString("paperlessdbConnection");
paperlessdbcontext pp_dbc = new paperlessdbcontext();
PaperlessDatabase db_Paperless = new PaperlessDatabase(pp_dbc);

//WBM_BackgroundProcessor.Polling.PaperlessPolling.customerAddress.Poll poll_customerAddress = new WBM_BackgroundProcessor.Polling.PaperlessPolling.customerAddress.Poll(db_Paperless);
//WBM_BackgroundProcessor.Polling.PaperlessPolling.carrier.Poll poll_carrier = new WBM_BackgroundProcessor.Polling.PaperlessPolling.carrier.Poll(db_Paperless);
//WBM_BackgroundProcessor.Polling.PaperlessPolling.location.Poll poll_location = new WBM_BackgroundProcessor.Polling.PaperlessPolling.location.Poll(db_Paperless);
//WBM_BackgroundProcessor.Polling.PaperlessPolling.stock.Poll poll_stock = new WBM_BackgroundProcessor.Polling.PaperlessPolling.stock.Poll(db_Paperless);
//WBM_BackgroundProcessor.Polling.PaperlessPolling.order.Poll poll_order = new WBM_BackgroundProcessor.Polling.PaperlessPolling.order.Poll(db_Paperless);
//WBM_BackgroundProcessor.Polling.PaperlessPolling.receipt.Poll poll_receipt = new WBM_BackgroundProcessor.Polling.PaperlessPolling.receipt.Poll(db_Paperless);
WBM_BackgroundProcessor.Polling.PaperlessPolling.CommonAPI.Username = config["WBMApi:Username"] ?? "";
WBM_BackgroundProcessor.Polling.PaperlessPolling.CommonAPI.Password = config["WBMApi:Password"] ?? "";
WBM_BackgroundProcessor.Polling.stockOnHandFile.Poll.ImportFolder = config["StockOnHandImport:Folder"] ?? "";
WBMdbcontext.ConnectionString = config.GetConnectionString("wbmdbConnection");
WBMdbcontext wbmp_dbc = new WBMdbcontext();
WBMDatabase db_wbm = new WBMDatabase(wbmp_dbc);

var host = Host.CreateDefaultBuilder(args)
    .UseWindowsService(options => {
        options.ServiceName = "WBM_BackgroundProcessor";
    })
    .ConfigureServices((hostContext, services) =>
    {
        services.AddHostedService(x => new Worker(db_Paperless, db_wbm));
    })
    .Build();
host.Run();

// See https://aka.ms/new-console-template for more information
Console.WriteLine("Hello, World!");
