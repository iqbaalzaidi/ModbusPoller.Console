using System;

namespace ModbusPoller.Console.Models
{
    public class MMFReading
    {
        public string ParamName { get; set; } = string.Empty;
        public decimal ParamValue { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = "OK";
    }
}