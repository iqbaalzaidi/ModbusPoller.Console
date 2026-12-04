namespace ModbusPoller.Console.Models;

public enum ModbusDataType
{
    UInt16,
    Int16,
    Int32,
    Float
}

public sealed class ModbusConfig
{
    public int Id { get; set; }

    public string IpAddress { get; set; } = string.Empty;

    public int Port { get; set; }

    public byte SlaveId { get; set; }

    public ushort RegisterAddress { get; set; }

    public ModbusDataType DataType { get; set; }

    public string Description { get; set; } = string.Empty;
}
