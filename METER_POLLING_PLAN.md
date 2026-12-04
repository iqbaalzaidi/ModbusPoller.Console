# Meter Polling & PostgreSQL Storage Plan

This document outlines how to load a list of meters (`metersn`, `gateway`, `port`, `slave_id`) from PostgreSQL, read their 4 register values (configured in SQLite `modbus_config_v2.db`), and insert one row per meter into `Tblarchenergys` (and optionally `databilling`).

---

## Architecture Overview

1. **PostgreSQL (`GetActiveMetersAsync`)** → Provides the list of meters (`MeterId` / `MeterSn`, `GatewayIp`, `Port`, `SlaveId`).
2. **SQLite (`DatabaseService.GetConfigurationsAsync`)** → Provides the 4 register definitions (`Param10180255`, `Param10380255`, `MD`, `Other`) from `modbus_config_v2.db`.
3. **Modbus TCP (`PollingHostedService`)** → Groups meters by `(GatewayIp, Port)`, connects once per gateway, reads the 4 registers for each `SlaveId`, and calls `SaveArchEnergyAsync`.
4. **PostgreSQL (`SaveArchEnergyAsync`)** → Inserts one row per meter into `Tblarchenergys` (and `databilling`).

---

## 1. New Model: `Models/MeterInfo.cs`

```csharp
namespace ModbusPoller.Console.Models;

public sealed class MeterInfo
{
    public int MeterId { get; set; }
    public string MeterSn { get; set; } = string.Empty;
    public string GatewayIp { get; set; } = string.Empty;
    public int Port { get; set; } = 502;
    public byte SlaveId { get; set; }
}
```

---

## 2. `Services/IPostgresService.cs`

Add `GetActiveMetersAsync` to the interface:

```csharp
// 2026-12-04 iqbal - get list of meters (metersn, gateway, port, slave_id) from PostgreSQL
Task<IReadOnlyList<MeterInfo>> GetActiveMetersAsync(CancellationToken cancellationToken = default);
```

---

## 3. `Services/PostgresService.cs`

Implement `GetActiveMetersAsync` (update the table/column names to match your PostgreSQL schema):

```csharp
// 2026-12-04 iqbal - load meter list from PostgreSQL
public async Task<IReadOnlyList<MeterInfo>> GetActiveMetersAsync(CancellationToken cancellationToken = default)
{
    const string sql = @"
        SELECT
            meterid AS MeterId,
            metersn AS MeterSn,
            gateway_ip AS GatewayIp,
            port AS Port,
            slave_id AS SlaveId
        FROM public.""Tblmeters""
        WHERE active = true;";

    await using var connection = new NpgsqlConnection(_connectionString);
    await connection.OpenAsync(cancellationToken);

    var results = await connection.QueryAsync<MeterInfo>(
        new CommandDefinition(sql, commandTimeout: 30, cancellationToken: cancellationToken));

    return results.AsList();
}
```

And if you also want `SaveArchEnergyAsync` to insert into both `Tblarchenergys` and `databilling`:

```csharp
const string sql = @"
INSERT INTO public.""Tblarchenergys""(
    ""Paramts"", ""Parammeterid"", ""Param10180255"", ""Param10380255"", ""Param10280255"", ""Param10480255"")
VALUES (@Paramts, @Parammeterid, @Param10180255, @Param10380255, @Param10280255, @Param10480255);

INSERT INTO public.""databilling""(
    ""Paramts"", ""Parammeterid"", ""Param10180255"", ""Param10380255"", ""Param10280255"", ""Param10480255"")
VALUES (@Paramts, @Parammeterid, @Param10180255, @Param10380255, @Param10280255, @Param10480255);";
```

---

## 4. `Services/PollingHostedService.cs`

In `ExecuteAsync`, load both the 4 register definitions (SQLite) and the meter list (PostgreSQL), then group by `(GatewayIp, Port)`:

```csharp
// 1. Load 4 register definitions from SQLite (modbus_config_v2.db)
var registerConfigs = await _databaseService.GetConfigurationsAsync(stoppingToken).ConfigureAwait(false);

// 2. Load meter list from PostgreSQL
var meters = await _postgresService.GetActiveMetersAsync(stoppingToken).ConfigureAwait(false);

// 3. Group meters by GatewayIp + Port (one TCP connection per gateway)
foreach (var gatewayGroup in meters.GroupBy(m => (m.GatewayIp, m.Port)))
{
    if (!IPAddress.TryParse(gatewayGroup.Key.GatewayIp, out var ipAddress))
    {
        _logger.LogWarning("Skipping gateway {Ip}:{Port} due to invalid IP.", gatewayGroup.Key.GatewayIp, gatewayGroup.Key.Port);
        continue;
    }

    var client = _modbusService.CreateClient();
    var endpoint = new IPEndPoint(ipAddress, gatewayGroup.Key.Port);

    try
    {
        client.Connect(endpoint);

        foreach (var meter in gatewayGroup)
        {
            var meterValues = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

            foreach (var reg in registerConfigs)
            {
                var registerCount = _modbusService.GetRegisterCount(reg.DataType);
                var registers = client.ReadHoldingRegisters<ushort>(meter.SlaveId, reg.RegisterAddress, registerCount).ToArray();
                var value = ToFloat2(registers[0], registers[1]);

                if (!string.IsNullOrWhiteSpace(reg.Description))
                {
                    meterValues[reg.Description] = Convert.ToDecimal(value);
                }
            }

            if (meterValues.Count > 0)
            {
                meterValues.TryGetValue("Param10180255", out var p10180255);
                meterValues.TryGetValue("Param10380255", out var p10380255);
                meterValues.TryGetValue("MD", out var pMd);
                meterValues.TryGetValue("Other", out var pOther);

                await _postgresService.SaveArchEnergyAsync(
                    meterId: meter.MeterId,
                    timestamp: DateTime.UtcNow,
                    param10180255: meterValues.ContainsKey("Param10180255") ? p10180255 : 0,
                    param10380255: meterValues.ContainsKey("Param10380255") ? p10380255 : 0,
                    paramMd: meterValues.ContainsKey("MD") ? pMd : 0,
                    paramOther: meterValues.ContainsKey("Other") ? pOther : 0,
                    cancellationToken: stoppingToken);
            }
        }
    }
    finally
    {
        if (client.IsConnected)
            client.Disconnect();
    }
}
```
