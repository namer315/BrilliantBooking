using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.DTO;
using Data.DTO.Common;
using Data.VO.Location;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BrilliantBooking.Components.Dialog;

public partial class LocationPickerDialog
{
    private RestaurantFDM _fdm = new();

    [Inject] private IMessageBoxService MessageBoxService { get; set; } = default!;
    [Inject] private BookingUiStateService UiState { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;


    private GeoLocationDTO? GeoLocation { get; set; }

    private sealed record Region(string Value, string Label, double Latitude, double Longitude);

    private static readonly IReadOnlyList<Region> Locations = new[]
    {
    new Region("Cape Town, SA", "Cape Town City & Atlantic Seaboard", -33.9249, 18.4241),
    new Region("Franschhoek, Winelands", "Franschhoek & Stellenbosch", -33.9100, 19.1200),
    new Region("Constantia Valley", "Constantia Wine Route", -34.0250, 18.4300)
};

    private string _searchText = string.Empty;
    private bool _detecting;
    private string? _statusMessage;

    private IEnumerable<Region> FilteredLocations =>
        string.IsNullOrWhiteSpace(_searchText)
            ? Locations
            : Locations.Where(r =>
                r.Label.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                r.Value.Contains(_searchText, StringComparison.OrdinalIgnoreCase));

    private void OnSearchInput(ChangeEventArgs e)
    {
        _searchText = e.Value?.ToString() ?? string.Empty;
    }

    private void SelectRegion(string value)
    {
        _statusMessage = null;
        UiState.SetLocation(value);
    }

    private async Task UseCurrentLocationAsync()
    {
        _detecting = true;
        _statusMessage = null;
        try
        {
            await LocateMeAsync();
            // Requires a JS helper (wwwroot) that wraps navigator.geolocation.getCurrentPosition
            // and returns { latitude, longitude }.
            var pos = await JS.InvokeAsync<GeoPosition>("brilliantGeo.getCurrentPosition");

            var nearest = Locations
                .OrderBy(r => DistanceKm(pos.Latitude, pos.Longitude, r.Latitude, r.Longitude))
                .First();

            SelectRegion(nearest.Value);
        }
        catch (JSException)
        {
            _statusMessage = "Location access was denied or is unavailable. Please choose an area below.";
        }
        finally
        {
            _detecting = false;
        }
    }

    private static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371;
        double dLat = (lat2 - lat1) * Math.PI / 180;
        double dLon = (lon2 - lon1) * Math.PI / 180;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) *
                   Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private sealed record GeoPosition(double Latitude, double Longitude);

    protected override void OnInitialized() => UiState.Changed += StateHasChanged;
    public void Dispose() => UiState.Changed -= StateHasChanged;

    private async Task LocateMeAsync(bool highAccuracy = true)
    {
        //LocationStatus = "Detecting your location...";
        StateHasChanged();
        try
        {
            GeoLocation = await JS.GetLocationAsync(highAccuracy);
            //LocationStatus = GeoLocation.IsFallback
            //    ? $"Approximate location via IP network. GPS: {GeoLocation.FallbackReason}"
            //    : "Exact location located.";
            StateHasChanged();

            GeoLocation.Address = await JS.GetAddressAsync(GeoLocation.Latitude, GeoLocation.Longitude);
            CityVO city = await _fdm.GetCityBy(GeoLocation);
        }
        catch (JSException ex)
        {
            //LocationStatus = "Unable to detect your location.";
            MessageBoxService.ShowException(ex);
        }
        finally
        {
            StateHasChanged();
        }
    }

}