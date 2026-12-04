using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModbusPoller.Console.Services;
using ModbusPoller.Console.Models;
using System.Security.Cryptography;

public class SoapBackgroundService : BackgroundService
{
    private readonly ILogger<SoapBackgroundService> _logger;
    private readonly ISoapService _soapService;
    private readonly IPostgresService _postgresService;
    private readonly int _pollingIntervalSeconds;

    public SoapBackgroundService(
        ILogger<SoapBackgroundService> logger,
        ISoapService soapService,
        IPostgresService postgresService,
        IConfiguration configuration)
    {
        _logger = logger;
        _soapService = soapService;
        _postgresService = postgresService;
        _pollingIntervalSeconds = configuration.GetValue<int>("SoapService:PollingIntervalSeconds", 300); // Default 5 minutes
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SOAP Background Service started with interval: {Interval} seconds", _pollingIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogDebug("Fetching forecast data...");
                var forecast = await _soapService.GetNext15MinForecastAsync(stoppingToken);

                if (forecast?.Intervals?.Intervals != null && forecast.Intervals.Intervals.Any())
                {
                    _logger.LogInformation("=== 15-Minute Forecast ===");
                    foreach (var interval in forecast.Intervals.Intervals)
                    {
                        _logger.LogInformation(
                            "{StartTime} to {EndTime}: {PlantDescription} - {Value}",
                            interval.IntervalStartTime,
                            interval.IntervalEndTime,
                            forecast.PlantDescription,
                            interval.ForecastValue);


                        // Write forecast value to text file
                        try
                        {
                            string filePath = "./Database/push_value.txt";
                            await File.WriteAllTextAsync(filePath, interval.ForecastValue.ToString(), stoppingToken);
                            _logger.LogInformation("Forecast value {Value} written to {FilePath}", interval.ForecastValue, filePath);
                        }
                        catch (Exception ex)
                        {
                            //_logger.LogError(ex, "Error writing forecast value to file");
                            _logger.LogError("Error writing forecast value to file");
                        }


                        // Save forecast data to database
                        try
                        {
                            var reading = new MMFReading
                            {
                                ParamName = "S1-MW",
                                ParamValue = Convert.ToDecimal(interval.ForecastValue),
                                Timestamp = DateTime.UtcNow,
                                Status = "OK"
                            };

                            var success = await _postgresService.SaveMMFReadingAsync(reading, stoppingToken);
                            if (!success)
                            {
                                _logger.LogWarning("Failed to save forecast reading for {PlantDescription} at {StartTime}",
                                    forecast.PlantDescription, interval.IntervalStartTime);
                            }
                            else
                            {
                                _logger.LogInformation("Saved forecast reading for {PlantDescription} at {StartTime} with value {ParamValue}",
                                    forecast.PlantDescription, interval.IntervalStartTime, interval.ForecastValue);
                            }

                            try
                            {
                                //20260128 jy - second MW for completion sake
                                reading.ParamName = "S2-MW";

                                var success2 = await _postgresService.SaveMMFReadingAsync(reading, stoppingToken);
                                if (!success)
                                {
                                    _logger.LogWarning("Failed to save forecast reading for {PlantDescription} at {StartTime}",
                                        forecast.PlantDescription, interval.IntervalStartTime);
                                }
                                else
                                {
                                    _logger.LogInformation("Saved forecast reading for {PlantDescription} at {StartTime} with value {ParamValue}",
                                        forecast.PlantDescription, interval.IntervalStartTime, interval.ForecastValue);
                                }

                            }

                            catch (Exception ex)
                            {
                                //_logger.LogError(ex, "Error saving forecast 2 reading to database");
                                _logger.LogError("Error saving forecast 2 reading to database");
                            }


                        }
                        catch (Exception ex)
                        {
                            //_logger.LogError(ex, "Error saving forecast 1 reading to database");
                            _logger.LogError("Error saving forecast 1 reading to database");
                        }
                    }
                }
                else
                {
                    _logger.LogInformation("No forecast data available");
                }
            }
            catch (Exception ex)
            {
                //_logger.LogError(ex, "Error fetching forecast data");
                _logger.LogError("Error fetching forecast data");
            }

            await Task.Delay(TimeSpan.FromSeconds(_pollingIntervalSeconds), stoppingToken);
        }
    }
}