using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.Sqlite;
using ModbusPoller.Console.Models;
//using System.Linq;

namespace ModbusPoller.Console.Services;

public sealed class DatabaseService
{
    private const string SelectSql = @"SELECT Id, IpAddress, Port, SlaveId, RegisterAddress, DataType, Description FROM ModbusConfigs";

    private readonly string _connectionString;

    public DatabaseService(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<IReadOnlyList<ModbusConfig>> GetConfigurationsAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        var command = new CommandDefinition(SelectSql, cancellationToken: cancellationToken);
        var results = await connection.QueryAsync<ModbusConfig>(command).ConfigureAwait(false);

        return results.AsList();
    }

    public async Task<(byte UnitId, ushort StartAddress)> GetWriteConfigurationAsync(CancellationToken cancellationToken)
    {
        const string sql = @"SELECT SlaveId, RegisterAddress FROM WriteModbusConfigs LIMIT 1";
        
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        var result = await connection.QueryFirstOrDefaultAsync<(byte, ushort)>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));
            
        // Return default values if no record found
        return result != default ? result : (UnitId: (byte)1, StartAddress: (ushort)0);
    }
}
