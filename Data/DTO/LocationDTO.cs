namespace Data.DTO;

public class LocationDTO
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>Accuracy of latitude/longitude in meters.</summary>
    public double Accuracy { get; set; }

    /// <summary>Altitude in meters above the WGS84 ellipsoid, or null if unavailable.</summary>
    public double? Altitude { get; set; }

    /// <summary>Accuracy of altitude in meters, or null if unavailable.</summary>
    public double? AltitudeAccuracy { get; set; }

    /// <summary>Direction of travel in degrees clockwise from true north, or null if unavailable.</summary>
    public double? Heading { get; set; }

    /// <summary>Speed in meters per second, or null if unavailable.</summary>
    public double? Speed { get; set; }

    /// <summary>Time the position was acquired, in milliseconds since the Unix epoch.</summary>
    public long Timestamp { get; set; }

    /// <summary>Country resolved by reverse geocoding, or null if unavailable.</summary>
    public string? Country { get; set; }
    public string? CountryCode { get; set; }
    public string? Town { get; set; }
    
    /// <summary>City, town, or village resolved by reverse geocoding, or null if unavailable.</summary>
    public string? City { get; set; }

    /// <summary>Area (suburb, neighbourhood, or county) resolved by reverse geocoding, or null if unavailable.</summary>
    public string? Area { get; set; }
}
