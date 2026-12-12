namespace Data.DTO.Common;

public class GeoLocationDTO
{
    public string Source { get; set; } = string.Empty;
    public bool IsFallback { get; set; }
    public string? FallbackReason { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double? Accuracy { get; set; }
    public double? Altitude { get; set; }
    public IPLocationDTO? Ip { get; set; }
    public GeoAddressDTO? Address { get; set; }
    public GeoLocationErrorDTO? LocationError { get; set; }
}

public class GeoLocationErrorDTO
{
    public string? Name { get; set; }
    public int? Code { get; set; }
    public string? Message { get; set; }
}

public class GeoAddressDTO
{
    public string Country { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string Continent { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Municipality { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string StateRegion { get; set; } = string.Empty;
    public string Subarea { get; set; } = string.Empty;
    public string Road { get; set; } = string.Empty;
    public string FullAddress { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
}
