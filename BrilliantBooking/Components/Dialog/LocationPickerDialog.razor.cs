using BrilliantBooking.Common;
using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.DTO;
using Data.DTO.Common;
using Data.Search;
using Data.VO.Location;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BrilliantBooking.Components.Dialog;

public partial class LocationPickerDialog
{
    private SiteFDM _fdm = new();
    private LocationSH Search = new();
    private GeoLocationDTO? GeoLocation { get; set; }
    private IList<CityVO> CityList { get; set; } = new List<CityVO>();

    [Inject] private IMessageBoxService MessageBoxService { get; set; } = default!;
    [Inject] private BookingUiStateService UiState { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;



    private string? StatusCurrentLocationMessage;

    private sealed record Region(string Value, string Label, double Latitude, double Longitude);

    private static readonly IReadOnlyList<Region> Locations = new[]
    {
    new Region("Cape Town, SA", "Cape Town City & Atlantic Seaboard", -33.9249, 18.4241),
    new Region("Franschhoek, Winelands", "Franschhoek & Stellenbosch", -33.9100, 19.1200),
    new Region("Constantia Valley", "Constantia Wine Route", -34.0250, 18.4300)
};
    private bool _detecting;

    #region Life Cycle

    protected override async Task OnInitializedAsync()
    {
        try
        {
            InitializeSearch();
        }
        catch (Exception ex)
        {

        }
    }


    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if(firstRender)
        {
            await InitializeCurrentCityAsync();

        }
    }

    private async Task InitializeCurrentCityAsync()
    {
        try
        {
            CityVO city = await SiteHelper.GetCity(JS , (MessageBoxService)MessageBoxService);
            UiState.SetCity(city);
        }
        catch (Exception ex)
        {
            StatusCurrentLocationMessage = ex.Message;
        }
    }

    #endregion Life Cycle

    private void InitializeSearch()
    {
        //CityList = getCit
    }

    private async void OnSearchInput(ChangeEventArgs e)
    {
        Search.Text = e.Value?.ToString() ?? string.Empty;
        await dgSearch();
    }
    private async Task dgSearch()
    {
        try
        {
            if (string.IsNullOrEmpty(Search.Text))
            {
                CityList.Clear();
                return;
            }

            CityList = await _fdm.GetCityBy(Search);
        }
        catch(Exception ex)
        {
            MessageBoxService.ShowException(ex);
        }
    }
    private void SelectRegion(CityVO city)
    {
        StatusCurrentLocationMessage = null;
        UiState.SetCity(city);
    }

    private async Task UseCurrentLocationAsync()
    {
        await InitializeCurrentCityAsync();
    }

    protected override void OnInitialized() => UiState.Changed += StateHasChanged;
    public void Dispose() => UiState.Changed -= StateHasChanged;
}