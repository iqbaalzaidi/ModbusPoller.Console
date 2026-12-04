using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentModbus;
using System.Net;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModbusPoller.Console.Configuration;
using ModbusPoller.Console.Models;
using ModbusPoller.Console.Services;

namespace ModbusPoller.Console.Services;

public sealed class PollingHostedService : BackgroundService
{
    private readonly ILogger<PollingHostedService> _logger;
    private readonly DatabaseService _databaseService;
    private readonly ModbusService _modbusService;
    private readonly AppSettings _settings;

    private readonly IPostgresService _postgresService;

    public PollingHostedService(
        ILogger<PollingHostedService> logger,
        DatabaseService databaseService,
        ModbusService modbusService,
        AppSettings settings,
        IPostgresService postgresService)
    {
        _logger = logger;
        _databaseService = databaseService;
        _modbusService = modbusService;
        _settings = settings;
        _postgresService = postgresService;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        bool bRunOnce = true; // 20260303 jy - to terminate after one iteration

        int runCount = 0; // 20260303 counter for multiple iterations
        //const int maxRuns = 3; // 20260303 run exactly 3 times
        const int maxRuns = 2; // 20260609 jy
        int iMilliSec = _settings.PollingIntervalSeconds * 1000; // 20260609 jy

        while (!stoppingToken.IsCancellationRequested)
        {
            IReadOnlyList<ModbusConfig> configs;
            try
            {
                configs = await _databaseService.GetConfigurationsAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                //_logger.LogError(ex, "Failed to load Modbus configurations.");
                _logger.LogError("Failed to load Modbus configurations.");
                //await DelayAsync(stoppingToken).ConfigureAwait(false);
                //await Task.Delay(1000); // 20260609 jy
                Thread.Sleep(iMilliSec);// 20260609 jy
                continue;
            }

            foreach (var endpointGroup in configs.GroupBy(c => (c.IpAddress, c.Port)))
            {
                if (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                if (!IPAddress.TryParse(endpointGroup.Key.IpAddress, out var ipAddress))
                {
                    _logger.LogWarning("Skipping endpoint {Ip}:{Port} due to invalid IP address.", endpointGroup.Key.IpAddress, endpointGroup.Key.Port);
                    continue;
                }

                var client = _modbusService.CreateClient();
                var endpoint = new IPEndPoint(ipAddress, endpointGroup.Key.Port);

                try
                {
                    client.Connect(endpoint);
                }
                catch (TimeoutException timeoutEx)
                {
                    _logger.LogWarning(timeoutEx, "Device {Ip} unreachable", endpointGroup.Key.IpAddress);
                    continue;
                }
                catch (Exception ex)
                {
                    //_logger.LogWarning(ex, "Device {Ip} unreachable", endpointGroup.Key.IpAddress);
                    _logger.LogWarning("Device {Ip} unreachable", endpointGroup.Key.IpAddress);
                    continue; //iqbal
                }

                /*
                 * 20260303 - jy - no write - will transf to another program for modbus slave/server only for MW
                 * 
                try
                {

                    // Write configuration from database
                    var (unitId, startAddress) = await _databaseService.GetWriteConfigurationAsync(stoppingToken).ConfigureAwait(false);

                    string path = "./Database/push_value.txt";
                    string text = System.IO.File.ReadAllText(path);
                    float myValue = float.Parse(text);

                    (var reg1b, var reg2b) = FromFloat(myValue);
                    _logger.LogInformation($"Registers (BA DC): {reg1b:X4} {reg2b:X4}");

                    // Prepare register array
                    ushort[] registers = new ushort[] { reg1b, reg2b };

                    // Write to holding registers (function code 16)
                    _logger.LogInformation($"Writing to unit ID: {unitId}, start address: {startAddress}, value: {text}");
                    client.WriteMultipleRegisters(unitIdentifier: unitId, startingAddress: startAddress, registers);

                    _logger.LogInformation("Float value written successfully!");

                    // Read back the same two registers
                    var readRegs = client.ReadHoldingRegisters<ushort>(unitIdentifier: unitId, startingAddress: startAddress, count: 2).ToArray();


                    // Convert back to float
                    float readValue = ToFloat(readRegs[0], readRegs[1]);

                    _logger.LogInformation("Read back float: " + readValue);


                }
                catch (TimeoutException timeoutEx)
                {
                    _logger.LogWarning(timeoutEx,
                        "Timeout writing on {Ip}", endpointGroup.Key.IpAddress);
                }
                catch (Exception ex)
                {
                    //_logger.LogError(ex, "Failed to write on {Ip}: {Message}",endpointGroup.Key.IpAddress, ex.Message);
                    _logger.LogError("Unable to write on {Ip}", endpointGroup.Key.IpAddress);
                }

                */

                try
                {
                    foreach (var slaveGroup in endpointGroup.GroupBy(c => c.SlaveId))
                    {
                        if (stoppingToken.IsCancellationRequested)
                        {
                            break;
                        }

                        // 2026-12-04 iqbal - collect 4 meter values per slave before inserting one row into Tblarchenergys
                        var meterValues = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

                        foreach (var config in slaveGroup)
                        {
                            if (stoppingToken.IsCancellationRequested)
                            {
                                break;
                            }

                            var registerCount = _modbusService.GetRegisterCount(config.DataType);

                            try
                            {
                                /*
                                _logger.LogInformation("I'm here!");
                                
                                _logger.LogInformation(slaveGroup.Key.ToString());
                                _logger.LogInformation(config.RegisterAddress.ToString());
                                _logger.LogInformation(registerCount.ToString());
                                */

                                // iqbal -- for testing need to comment 
                                // Reads holding registers from the meter
                                 var registers = client.ReadHoldingRegisters<ushort>(slaveGroup.Key, config.RegisterAddress, registerCount).ToArray();

                                /*
                                _logger.LogInformation("I'm here too!");
                                _logger.LogInformation(registers.ToString());
                                */

                                /*
                                var buffer = new byte[registerCount * 2];
                                for (var i = 0; i < registerCount; i++)

                                {
                                    var registerValue = registers[i];
                                    buffer[i * 2] = (byte)(registerValue >> 8);
                                    buffer[i * 2 + 1] = (byte)(registerValue & 0xFF);
                                }
                                */

                                /*
                                float temp = 0;
                                uint p;
                                p = ((uint)registers[1] << 16) | registers[0];

                                byte[] bytes = BitConverter.GetBytes(p);
                                Array.Reverse(bytes);

                                temp = BitConverter.ToSingle(bytes, 0);
                                string value = temp.ToString("F4");

                                //_logger.LogInformation("This is: " + formattedTemp);
                                */

                                //var value = _modbusService.ConvertValue(config.DataType, buffer);
                                
                                // iqbal  -- for testing need to comment 
                                // Converts the 2 registers into a float
                                var value = ToFloat2(registers[0], registers[1]);

                                // iqbal
                                // 1. Read the fake value from push_value.txt (e.g., 27.28)
                                // string fakeText = await System.IO.File.ReadAllTextAsync("./Database/push_value.txt", stoppingToken);
                                // float value = float.Parse(fakeText.Trim());

                                // Save to database
                                if (!string.IsNullOrWhiteSpace(config.Description))
                                {
                                    meterValues[config.Description] = Convert.ToDecimal(value);
                                }

                                /*
                                try
                                {
                                    var reading = new MMFReading
                                    {
                                        ParamName = config.Description,
                                        ParamValue = Convert.ToDecimal(value),
                                        Timestamp = DateTime.UtcNow,
                                        Status = "OK"
                                    };

                                    var success = await _postgresService.SaveMMFReadingAsync(reading, stoppingToken);
                                    if (!success)
                                    {
                                        _logger.LogWarning("Failed to save reading for {ParamName}", reading.ParamName);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    //_logger.LogError(ex, "Error saving reading to database");
                                    _logger.LogError("Error saving reading to database");
                                }
                                */

                                _logger.LogInformation(
                                    "{Timestamp:u} | {Ip} | Slave: {SlaveId} | {Description} ({Address}) | Value: {Value}",
                                    DateTimeOffset.Now,
                                    endpointGroup.Key.IpAddress,
                                    slaveGroup.Key,
                                    config.Description,
                                    config.RegisterAddress,
                                    value);
                            }
                            catch (TimeoutException timeoutEx)
                            {
                                _logger.LogWarning(timeoutEx,
                                    "Timeout reading {Address} on {Ip}",
                                    config.RegisterAddress,
                                    endpointGroup.Key.IpAddress);
                            }
                            catch (Exception ex)
                            {
                                //_logger.LogError(ex, "Failed to read {Address} on {Ip}: {Message}", config.RegisterAddress, endpointGroup.Key.IpAddress, ex.Message);
                                _logger.LogError("Failed to read {Address} on {Ip}: {Message}", config.RegisterAddress, endpointGroup.Key.IpAddress, ex.Message);
                            }
                        }

                        // 2026-12-04 iqbal - save collected meter values into one row in Tblarchenergys
                        if (meterValues.Count > 0)
                        {
                            try
                            {
                                meterValues.TryGetValue("Param10180255", out var p10180255);
                                meterValues.TryGetValue("Param10380255", out var p10380255);
                                meterValues.TryGetValue("MD", out var pMd);
                                meterValues.TryGetValue("Other", out var pOther);

                                var saved = await _postgresService.SaveArchEnergyAsync(
                                    meterId: slaveGroup.Key,
                                    timestamp: DateTime.UtcNow,
                                    param10180255: meterValues.ContainsKey("Param10180255") ? p10180255 : null,
                                    param10380255: meterValues.ContainsKey("Param10380255") ? p10380255 : null,
                                    paramMd: meterValues.ContainsKey("MD") ? pMd : null,
                                    paramOther: meterValues.ContainsKey("Other") ? pOther : null,
                                    cancellationToken: stoppingToken);

                                if (!saved)
                                {
                                    _logger.LogWarning("Failed to save Tblarchenergys row for MeterId {MeterId}", slaveGroup.Key);
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error saving Tblarchenergys row for MeterId {MeterId}", slaveGroup.Key);
                            }
                        }
                    }
                }
                finally
                {
                    if (client.IsConnected)
                    {
                        try
                        {
                            client.Disconnect();
                        }
                        catch (Exception disconnectEx)
                        {
                            _logger.LogWarning(disconnectEx, "Failed to disconnect from {Ip}:{Port} cleanly.", endpointGroup.Key.IpAddress, endpointGroup.Key.Port);
                        }
                    }
                }

                //await DelayAsync(stoppingToken).ConfigureAwait(false);
                Thread.Sleep(iMilliSec);// 20260609 jy

            }

            //_logger.LogInformation("About to check bRunOnce");
            //if (bRunOnce) break; //20260303 jy - to terminate after 1 iteration
            //if (bRunOnce) return; //20260303 jy - to terminate after 1 iteration

            // 20260303 jy
            runCount++;
            if (runCount >= maxRuns) break; //20260303 to terminate after 3 iterations

            //_logger.LogInformation("About to call DelayAsync");
            //await DelayAsync(stoppingToken).ConfigureAwait(false);
            Thread.Sleep(iMilliSec);// 20260609 jy

        }

        //_logger.LogInformation("ExecuteAsync exiting");

    }

    /// <summary>
    /// Converts two Modbus registers into a float, with options for word and byte swapping. This was BA DC
    /// </summary>
    public static float ToFloat(ushort reg1, ushort reg2, bool swapWords = false, bool swapBytes = true)
    {
        // Swap words if needed
        if (swapWords)
        {
            ushort temp = reg1;
            reg1 = reg2;
            reg2 = temp;
        }

        // Convert to byte arrays
        byte[] bytes1 = BitConverter.GetBytes(reg1);
        byte[] bytes2 = BitConverter.GetBytes(reg2);

        // Swap bytes inside each word if needed
        if (swapBytes)
        {
            Array.Reverse(bytes1);
            Array.Reverse(bytes2);
        }

        // Combine into 4-byte array
        byte[] floatBytes = new byte[4];
        Buffer.BlockCopy(bytes1, 0, floatBytes, 0, 2);
        Buffer.BlockCopy(bytes2, 0, floatBytes, 2, 2);

        // If system is little-endian but device is big-endian, reverse
        if (BitConverter.IsLittleEndian)
            Array.Reverse(floatBytes);

        return BitConverter.ToSingle(floatBytes, 0);
    }


    public static (ushort reg1, ushort reg2) FromFloat(float value, bool swapWords = false, bool swapBytes = true)
    {
        // Convert float to bytes
        byte[] floatBytes = BitConverter.GetBytes(value);

        // Reverse if system is little-endian (Modbus is big-endian)
        if (BitConverter.IsLittleEndian)
            Array.Reverse(floatBytes);

        // Split into two words
        byte[] bytes1 = new byte[2];
        byte[] bytes2 = new byte[2];
        Buffer.BlockCopy(floatBytes, 0, bytes1, 0, 2);
        Buffer.BlockCopy(floatBytes, 2, bytes2, 0, 2);

        // Swap bytes inside each word if needed
        if (swapBytes)
        {
            Array.Reverse(bytes1);
            Array.Reverse(bytes2);
        }

        ushort reg1 = BitConverter.ToUInt16(bytes1, 0);
        ushort reg2 = BitConverter.ToUInt16(bytes2, 0);

        // Swap words if needed
        if (swapWords)
        {
            ushort temp = reg1;
            reg1 = reg2;
            reg2 = temp;
        }

        return (reg1, reg2);
    }


    // 20260303 jy - new tofloat2 after meeting - LSR
    public static float ToFloat2(ushort reg1, ushort reg2, bool swapWords = true, bool swapBytes = false)
    {
        // Swap words if needed
        if (swapWords)
        {
            ushort temp = reg1;
            reg1 = reg2;
            reg2 = temp;
        }

        // Convert to byte arrays
        byte[] bytes1 = BitConverter.GetBytes(reg1);
        byte[] bytes2 = BitConverter.GetBytes(reg2);

        // Swap bytes inside each word if needed
        if (swapBytes)
        {
            Array.Reverse(bytes1);
            Array.Reverse(bytes2);
        }

        // Combine into 4-byte array
        byte[] floatBytes = new byte[4];
        Buffer.BlockCopy(bytes1, 0, floatBytes, 0, 2);
        Buffer.BlockCopy(bytes2, 0, floatBytes, 2, 2);

        // If system is little-endian but device is big-endian, reverse
        if (BitConverter.IsLittleEndian)
            Array.Reverse(floatBytes);

        return BitConverter.ToSingle(floatBytes, 0);
    }




    private Task DelayAsync(CancellationToken cancellationToken) =>
        Task.Delay(TimeSpan.FromSeconds(_settings.PollingIntervalSeconds), cancellationToken);
}
