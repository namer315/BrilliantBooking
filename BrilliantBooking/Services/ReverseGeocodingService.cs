using Data.DTO;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace BrilliantBooking.Services;

/// <summary>
/// Resolves country, city, and area from coordinates using OpenStreetMap Nominatim.
/// Usage policy: identify the application via User-Agent and keep requests to about 1 per second.
/// </summary>
public class ReverseGeocodingService
{
    private readonly HttpClient _http;

    public ReverseGeocodingService(HttpClient http)
    {
        _http = http;
    }

    public async Task<LocationDTO> EnrichAsync(LocationDTO location, CancellationToken cancellationToken = default)
    {
        var url = "reverse?format=jsonv2&addressdetails=1&accept-language=en" +
                  $"&lat={location.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                  $"&lon={location.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

        try
        {
            var result = await _http.GetFromJsonAsync<NominatimResponse>(url, cancellationToken);
            var address = result?.Address;
            if (address is null)
            {
                return location;
            }

            location.Country = address.Country;
            location.City = address.City ?? address.Town ?? address.Village ?? address.Municipality;
            location.Area = address.Suburb ?? address.Neighbourhood ?? address.County ?? address.State;
        }
        catch (HttpRequestException)
        {
            // Geocoding is optional; keep coordinates when the service is unavailable.
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Request timed out; keep coordinates.
        }

        return location;
    }

    private sealed class NominatimResponse
    {
        [JsonPropertyName("address")]
        public NominatimAddress? Address { get; set; }
    }

    private sealed class NominatimAddress
    {
        [JsonPropertyName("country")] public string? Country { get; set; }
        [JsonPropertyName("state")] public string? State { get; set; }
        [JsonPropertyName("county")] public string? County { get; set; }
        [JsonPropertyName("city")] public string? City { get; set; }
        [JsonPropertyName("town")] public string? Town { get; set; }
        [JsonPropertyName("village")] public string? Village { get; set; }
        [JsonPropertyName("municipality")] public string? Municipality { get; set; }
        [JsonPropertyName("suburb")] public string? Suburb { get; set; }
        [JsonPropertyName("neighbourhood")] public string? Neighbourhood { get; set; }
    }
}
