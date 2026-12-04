namespace ModbusPoller.Console.Configuration;

public sealed class AppSettings
{
    public int PollingIntervalSeconds { get; set; } = 5;

    public int ConnectTimeoutMs { get; set; } = 1_000;

    public int ReadTimeoutMs { get; set; } = 1_000;

    public string LogFilePath { get; set; } = "logs/modbus_log_.txt";

    public string DatabaseConnectionString { get; set; } = string.Empty;
}
