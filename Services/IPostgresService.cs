using ModbusPoller.Console.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ModbusPoller.Console.Services;

public interface IPostgresService
{
    Task<IEnumerable<T>> QueryAsync<T>(string sql, object? parameters = null, CancellationToken cancellationToken = default);
    Task<T> QueryFirstOrDefaultAsync<T>(string sql, object? parameters = null, CancellationToken cancellationToken = default);
    Task<int> ExecuteAsync(string sql, object? parameters = null, CancellationToken cancellationToken = default);

    Task<bool> SaveMMFReadingAsync(MMFReading reading, CancellationToken cancellationToken = default);
    // 2026-12-04 iqbal - insert 4 meter values into Tblarchenergys
    Task<bool> SaveArchEnergyAsync(int meterId, System.DateTime timestamp, decimal? param10180255, decimal? param10380255, decimal? paramMd, decimal? paramOther, CancellationToken cancellationToken = default);

}