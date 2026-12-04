using System;
using System.Threading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using ModbusPoller.Console.Configuration;
using ModbusPoller.Console.Services;
using Npgsql;
using ModbusPoller.Console.Models;


var builder = Host.CreateDefaultBuilder(args)
    .ConfigureAppConfiguration(configurationBuilder =>
    {
        configurationBuilder.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
    })
    .UseSerilog((context, services, loggerConfiguration) =>
    {
        var logFilePath = context.Configuration["AppSettings:LogFilePath"] ?? "logs/modbus_log_.txt";

        loggerConfiguration
            .ReadFrom.Configuration(context.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(logFilePath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7, shared: true);
    })
    .ConfigureServices((context, services) =>
    {
        var appSettings = context.Configuration.GetSection(nameof(AppSettings)).Get<AppSettings>() ?? new AppSettings();

        services.AddSingleton(appSettings);
        services.AddSingleton<DatabaseService>(provider => new DatabaseService(appSettings.DatabaseConnectionString));
        services.AddSingleton<ModbusService>(provider => new ModbusService(appSettings.ConnectTimeoutMs, appSettings.ReadTimeoutMs));

        // Add SOAP service
        services.Configure<SoapServiceSettings>(context.Configuration.GetSection(SoapServiceSettings.SectionName));
        services.AddHttpClient<ISoapService, SoapService>();
        services.AddScoped<ISoapService, SoapService>();

        services.AddHostedService<PollingHostedService>();

        services.Configure<PostgresSettings>(context.Configuration.GetSection(PostgresSettings.SectionName));
        services.AddScoped<IPostgresService, PostgresService>();

        //services.AddHostedService<SoapBackgroundService>(); // 20260303 jy - forecasting services not needed here - since joint testing of MMF - otherwise will overwrite MW from SCADA's MMF. Will do another ver for ForecastMW.
    });

using var host = builder.Build();
using var cts = new CancellationTokenSource();

Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    cts.Cancel();
};

//await host.RunAsync(cts.Token);

// 20260303 jy - use the following if want to timeout and end on its own.
var hostTask = host.RunAsync(cts.Token);
var timeoutTask = Task.Delay(TimeSpan.FromSeconds(30), cts.Token);
await Task.WhenAny(hostTask, timeoutTask);

await host.StopAsync(cts.Token); // 20260303 jy - to end the IHostedService framework with housekeeping

//Environment.Exit(0); // 20260303 jy - if the above cannot, then use this to end abruptly
