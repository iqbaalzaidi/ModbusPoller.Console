using System.Xml.Serialization;

namespace ModbusPoller.Console.Models;

public class SoapServiceSettings
{
    public const string SectionName = "SoapService";

    public string BaseUrl { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;
}

// Response models
[XmlRoot(ElementName = "PlantForecastIntervalNode", Namespace = "http://base.datacontract")]
public class PlantForecastIntervalNode
{
    [XmlElement("IntervalStartTime")]
    public string? IntervalStartTime { get; set; }

    [XmlElement("IntervalEndTime")]
    public string? IntervalEndTime { get; set; }

    [XmlElement("ForecastValue")]
    public decimal ForecastValue { get; set; }
}

[XmlRoot(ElementName = "PlantForecastIntervals", Namespace = "http://base.datacontract")]
public class PlantForecastIntervals
{
    [XmlElement("PlantForecastIntervalNode")]
    public List<PlantForecastIntervalNode>? Intervals { get; set; }
}

[XmlRoot(ElementName = "GetNext15MinForecastResult", Namespace = "LSS.solar.webservice")]
public class ForecastResult
{
    [XmlElement("PlantDescription", Namespace = "http://base.datacontract")]
    public string? PlantDescription { get; set; }

    [XmlElement("ForecastStartDate", Namespace = "http://base.datacontract")]
    public string? ForecastStartDate { get; set; }

    [XmlElement("ForecastEndDate", Namespace = "http://base.datacontract")]
    public string? ForecastEndDate { get; set; }

    [XmlElement("PlantForecastIntervals", Namespace = "http://base.datacontract")]
    public PlantForecastIntervals? Intervals { get; set; }
}