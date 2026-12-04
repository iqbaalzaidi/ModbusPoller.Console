namespace ModbusPoller.Console.Models;

public class PostgresSettings
{
    public const string SectionName = "Postgres";
    public string ConnectionString { get; set; } = string.Empty;
}