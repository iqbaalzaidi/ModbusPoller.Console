using Dapper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModbusPoller.Console.Models;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace ModbusPoller.Console.Services;

public class PostgresService : IPostgresService, IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<PostgresService> _logger;
    private IDbConnection _connection;

    public PostgresService(IOptions<PostgresSettings> settings, ILogger<PostgresService> logger)
    {
        _connectionString = settings?.Value?.ConnectionString ??
            throw new ArgumentNullException(nameof(settings), "PostgreSQL connection string is not configured");
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _connection = CreateConnection();
    }

    public async Task<IEnumerable<T>> QueryAsync<T>(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return await _connection.QueryAsync<T>(
                new CommandDefinition(
                    sql,
                    parameters,
                    commandTimeout: 30,
                    cancellationToken: cancellationToken));
        }
        catch (Exception ex)
        {
            //_logger.LogError(ex, "Error executing PostgreSQL query: {Sql}", sql);
            _logger.LogError("Error executing PostgreSQL query: {Sql}", sql);
            throw;
        }
    }

    public async Task<T> QueryFirstOrDefaultAsync<T>(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return await _connection.QueryFirstOrDefaultAsync<T>(
                new CommandDefinition(
                    sql,
                    parameters,
                    commandTimeout: 30,
                    cancellationToken: cancellationToken));
        }
        catch (Exception ex)
        {
            //_logger.LogError(ex, "Error executing PostgreSQL query: {Sql}", sql);
            _logger.LogError("Error executing PostgreSQL query: {Sql}", sql);
            throw;
        }
    }

    public async Task<int> ExecuteAsync(
        string sql,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return await _connection.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    parameters,
                    commandTimeout: 30,
                    cancellationToken: cancellationToken));
        }
        catch (Exception ex)
        {
            //_logger.LogError(ex, "Error executing PostgreSQL command: {Sql}", sql);
            _logger.LogError("Error executing PostgreSQL command: {Sql}", sql);
            throw;
        }
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_connection.State == ConnectionState.Open)
            return;

        if (_connection.State != ConnectionState.Closed)
        {
            try { _connection.Dispose(); } catch { /* Ignore */ }
            _connection = CreateConnection();
        }

        await ((NpgsqlConnection)_connection).OpenAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> SaveMMFReadingAsync(MMFReading reading, CancellationToken cancellationToken = default)
    {
        const string sql = @"
        UPDATE public.tblmmf 
            SET 
                paramval = @ParamValue,
                paramts = @Timestamp,
                paramstatus = @Status
            WHERE 
                paramname = @ParamName
            RETURNING paramid;";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var paramId = await connection.QueryFirstOrDefaultAsync<int?>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        reading.ParamName,
                        reading.ParamValue,
                        Timestamp = reading.Timestamp,
                        Status = reading.Status
                    },
                    commandTimeout: 30,
                    cancellationToken: cancellationToken));

            return paramId.HasValue && paramId.Value > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save MMF reading for {ParamName}: {Message}", reading.ParamName, ex.Message);
            return false;
        }
    }

    // 2026-12-04 iqbal - insert 4 meter values into one row in Tblarchenergys
    public async Task<bool> SaveArchEnergyAsync(
        int meterId,
        DateTime timestamp,
        decimal? param10180255,
        decimal? param10380255,
        decimal? paramMd,
        decimal? paramOther,
        CancellationToken cancellationToken = default)
    {
        // Note: Param10280255 (MD) and Param10480255 (4th value) are placeholders - update column names if needed
        const string sql = @"
        INSERT INTO public.""Tblarchenergys""(
            ""Paramts"", ""Parammeterid"", ""Param10180255"", ""Param10380255"", ""Param10280255"", ""Param10480255"")
        VALUES (@Paramts, @Parammeterid, @Param10180255, @Param10380255, @Param10280255, @Param10480255);";

        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var rows = await connection.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    new
                    {
                        Paramts = timestamp,
                        Parammeterid = meterId,
                        Param10180255 = param10180255,
                        Param10380255 = param10380255,
                        Param10280255 = paramMd,
                        Param10480255 = paramOther
                    },
                    commandTimeout: 30,
                    cancellationToken: cancellationToken));

            return rows > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save Tblarchenergys for MeterId {MeterId}: {Message}", meterId, ex.Message);
            return false;
        }
    }

    private IDbConnection CreateConnection()
    {
        return new NpgsqlConnection(_connectionString);
    }

    public void Dispose()
    {
        try
        {
            if (_connection != null)
            {
                if (_connection.State != ConnectionState.Closed)
                    _connection.Close();
                _connection.Dispose();
            }
        }
        catch (Exception ex)
        {
            //_logger.LogError(ex, "Error disposing PostgreSQL connection");
            _logger.LogError("Error disposing PostgreSQL connection");
        }
    }
}