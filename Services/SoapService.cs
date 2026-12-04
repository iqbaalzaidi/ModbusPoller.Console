using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Extensions.Options;
using ModbusPoller.Console.Models;

namespace ModbusPoller.Console.Services;

public class SoapService : ISoapService
{
    private readonly HttpClient _httpClient;
    private readonly SoapServiceSettings _settings;

    public SoapService(HttpClient httpClient, IOptions<SoapServiceSettings> settings)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _httpClient.Timeout = TimeSpan.FromSeconds(_settings.TimeoutSeconds);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml"));
    }

    public async Task<ForecastResult?> GetNext15MinForecastAsync(CancellationToken cancellationToken = default)
    {
        var envelope =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
            "<soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\" xmlns:tem=\"http://tempuri.org/\">" +
            "<soapenv:Header/>" +
            "<soapenv:Body>" +
            "<tem:GetNext15MinForecast>" +
            $"<tem:userName>{_settings.UserName}</tem:userName>" +
            $"<tem:password>{_settings.Password}</tem:password>" +
            "</tem:GetNext15MinForecast>" +
            "</soapenv:Body>" +
            "</soapenv:Envelope>";

        using var content = new StringContent(envelope, Encoding.UTF8, "text/xml");
        content.Headers.ContentType = new MediaTypeHeaderValue("text/xml");

        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.BaseUrl)
        {
            Content = content,
            Headers = { { "SOAPAction", "http://tempuri.org/IGsoWebservice/GetNext15MinForecast" } }
        };

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        return ParseSoapResponse(responseContent);
    }


    private static ForecastResult? ParseSoapResponse(string xmlResponse)
    {
        var xmlDoc = new XmlDocument();
        xmlDoc.LoadXml(xmlResponse);

        var nsManager = new XmlNamespaceManager(xmlDoc.NameTable);
        nsManager.AddNamespace("s", "http://schemas.xmlsoap.org/soap/envelope/");
        nsManager.AddNamespace("ns", "LSS.solar.webservice");

        var resultNode = xmlDoc.SelectSingleNode("//ns:GetNext15MinForecastResult", nsManager);
        if (resultNode == null) return null;

        using var reader = new StringReader(resultNode.OuterXml);
        var serializer = new XmlSerializer(typeof(ForecastResult), new XmlRootAttribute("GetNext15MinForecastResult")
        {
            Namespace = "LSS.solar.webservice"
        });

        return (ForecastResult?)serializer.Deserialize(reader);
    }
}