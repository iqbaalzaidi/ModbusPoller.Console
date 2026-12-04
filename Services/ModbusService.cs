using System;
using System.Buffers.Binary;
using FluentModbus;
using ModbusPoller.Console.Models;

namespace ModbusPoller.Console.Services;

public sealed class ModbusService
{
    private readonly int _connectTimeoutMs;
    private readonly int _readTimeoutMs;

    public ModbusService(int connectTimeoutMs, int readTimeoutMs)
    {
        _connectTimeoutMs = connectTimeoutMs;
        _readTimeoutMs = readTimeoutMs;
    }

    public ModbusTcpClient CreateClient()
    {
        var client = new ModbusTcpClient
        {
            ConnectTimeout = _connectTimeoutMs,
            ReadTimeout = _readTimeoutMs
        };

        return client;
    }

    public ushort GetRegisterCount(ModbusDataType dataType) => dataType switch
    {
        ModbusDataType.Float => 2,
        ModbusDataType.Int32 => 2,
        _ => 1
    };

    public object ConvertValue(ModbusDataType dataType, ReadOnlySpan<byte> buffer) => dataType switch
    {
        ModbusDataType.UInt16 => BinaryPrimitives.ReadUInt16BigEndian(buffer),
        ModbusDataType.Int16 => BinaryPrimitives.ReadInt16BigEndian(buffer),
        ModbusDataType.Int32 => BinaryPrimitives.ReadInt32BigEndian(buffer),
        ModbusDataType.Float => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(buffer)),
        _ => throw new ArgumentOutOfRangeException(nameof(dataType), dataType, "Unsupported data type")
    };
}
