using ModbusPoller.Console.Models;

namespace ModbusPoller.Console.Services;

public interface ISoapService
{
    Task<ForecastResult?> GetNext15MinForecastAsync(CancellationToken cancellationToken = default);
}