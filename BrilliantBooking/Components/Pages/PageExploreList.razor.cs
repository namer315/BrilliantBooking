using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using BrilliantBooking.Services;
using Data.DTO;
using Data.DTO.Common;
using Data.Search;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Diagnostics;
using static BrilliantBooking.Components.Pages.HomeBase;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.Explore)]
[RouteAccess]
public partial class PageExploreList
{
    private RestaurantFDM _fdm = new();
    private RestaurantSH Search = new();
    private IList<RestaurantVO> RestaurantLsit = new List<RestaurantVO>();
    private RestaurantVO? SelectedRestaurant;
    private LocationDTO? UserLocation;
    public IList<string> CuisineList => RestaurantLsit.Select(x => x.Cuisine).ToList();

    public IReadOnlyList<(string Value , string Label)> Prices { get; } = new[]
    {
        ("all", "All Prices"), ("$$", "$$ (Moderate)"), ("$$$", "$$$ (Fine)"), ("$$$$", "$$$$ (Luxury)")
    };

    public IReadOnlyList<(string Value , string Label)> Categories { get; } = new[]
    {
        ("all", "All Venues"), ("Seafood", "Waterfront & Seafood"), ("French", "Michelin & Fine Dining"),
        ("Japanese", "Japanese Omakase"), ("Italian", "Terrace Italian")
    };


    [Inject] public BookingUiStateService UiState { get; set; } = null!;
    [Inject] public ReverseGeocodingService GeocodingService { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        try
        {

            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await JS.InvokeVoidAsync("refreshReserveIcons");
            /*try
            {
                //var Position = await JS.InvokeAsync<object?>("locationHelper.getPosition");
                var location = await JS.InvokeAsync<LocationDTO?>("locationHelper.getLocation");
                if (location is not null)
                {
                    UserLocation = await GeocodingService.EnrichAsync(location);
                }
                else
                {

                    UserLocation = await JS.InvokeAsync<LocationDTO?>("locationHelper.getLocation");
                }

                IPLocationDTO? _location = await JS.InvokeAsync<IPLocationDTO>(
            "locationService.getIpLocation");
                StateHasChanged();
            }
            catch (JSException ex)
            {
                ShowException(ex);
            }*/
        }
    }

    private async Task dgSearch()
    {
        RestaurantLsit = await _fdm.GetRestaurantLsitBy(Search).ShowProcessing(this);
    }

    public async void Reset()
    {
        Search.Text = string.Empty;
        await dgSearch();
    }

    public void ToggleFavorite(RestaurantVO restaurant)
    {

    }


    private static string GetImageSrc(RestaurantVO restaurant)
    {
        var photo = restaurant.PhotoList.FirstOrDefault();
        return photo?.Photo is { Length: > 0 } bytes
            ? bytes.ToImage()
            //? $"data:image/jpeg;base64,{Convert.ToBase64String(bytes)}"
            : restaurant.ImageUrl;
    }

    private void OpenRestaurant(RestaurantVO restaurant)
    {
        SelectedRestaurant = restaurant;
    }

    private void CloseRestaurant()
    {
        SelectedRestaurant = null;
    }


    private void StartBooking(RestaurantVO restaurant)
    {
        NavigationManager.NavigateToBooking(restaurant: restaurant);
    }
}