using BrilliantBooking.Common;
using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Business;
using Data.DTO;
using Data.DTO.Common;
using Data.Extensions;
using Data.Search;
using Data.VO.Location;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Diagnostics;
using System.Globalization;
using System.Text;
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
    private LocationDTO? UserLocation;
    private GeoLocationDTO? GeoLocation;
    private bool IsLocating;
    private string LocationStatus = string.Empty;
    public IList<CuisineVO> CuisineList = new List<CuisineVO>();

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
    [Inject] public SiteService SiteService { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            await InitializeSearch();
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private async Task InitializeSearch()
    {
        Search.OnChange = async () => await InvokeAsync(StateHasChanged);
        CuisineList = await _fdm.GetCuisineList();
        CuisineList.AddAllPlaceholder();

        SiteService.OnSearch = async () =>
        {
            Search.City = SiteService.City;
            await dgSearch();
        };

        if (SiteService.City is null)
        {
            //CityVO city = await SiteHelper.GetCity(JS , false);
            //UiState.SetCity(city);
            //Search.City = city;
            
        }
        else
            Search.City = SiteService.City;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (firstRender)
        {
            try
            {
                await LocateMeAsync(true);
            }
            catch (JSException ex)
            {
                ShowException(ex);
            }
        }
    }

    private async Task LocateMeAsync(bool highAccuracy = true)
    {
        IsLocating = true;
        LocationStatus = "Detecting your location...";
        StateHasChanged();
        try
        {
            GeoLocation = await JS.GetLocationAsync(highAccuracy);
            LocationStatus = GeoLocation.IsFallback
                ? $"Approximate location via IP network. GPS: {GeoLocation.FallbackReason}"
                : "Exact location located.";
            StateHasChanged();

            GeoLocation.Address = await JS.GetAddressAsync(GeoLocation.Latitude, GeoLocation.Longitude);
        }
        catch (JSException ex)
        {
            LocationStatus = "Unable to detect your location.";
            ShowException(ex);
        }
        finally
        {
            IsLocating = false;
            StateHasChanged();
        }
    }

    private async Task dgSearch()
    {   
        if(Search.City is null)
        {
            RestaurantLsit.Clear();
            return;
        }

        RestaurantLsit = await _fdm.GetRestaurantLsitBy(Search).ShowProcessing(this);
        //_ = Task.Run( async () => {
        //    RestaurantLsit = await _fdm.GetRestaurantLsitBy(Search).ShowProcessing(this);
        //    await InvokeAsync(StateHasChanged);
        //});
    }

    public async void Reset()
    {
        Search.Text = string.Empty;
        await dgSearch();
    }

    private bool IsCuisineSelected(CuisineVO cuisine) => cuisine.Id == (Search.Cuisine?.Id ?? Guid.Empty);

    private async Task SetCuisine(CuisineVO cuisine)
    {
        Search.Cuisine = cuisine.Id == Guid.Empty
            ? null!
            : CuisineList.FirstOrDefault(c => c.Id == cuisine.Id);

        await dgSearch();
    }

    public void ToggleFavorite(RestaurantVO restaurant)
    {

    }


    private static List<byte[]> GetPhotos(RestaurantVO restaurant)
    {
        return restaurant.PhotoList
            .Where(p => p.Photo is { Length: > 0 })
            .Select(p => p.Photo!)
            .ToList();
    }

    private static string GetSlideshowCss(int cardIndex, int photoCount)
    {
        if (photoCount < 2)
        {
            return string.Empty;
        }

        var slot = 100d / photoCount;
        var fade = slot * 0.1;
        var css = new StringBuilder();
        for (var p = 0; p < photoCount; p++)
        {
            var start = p * slot;
            var end = start + slot;
            css.Append($"@keyframes sf-{cardIndex}-{p}{{" +
                $"0%{{opacity:0;transform:scale(1.08)}}" +
                $"{F(start)}%{{opacity:0;transform:scale(1.08)}}" +
                $"{F(start + fade)}%{{opacity:1;transform:scale(1.04)}}" +
                $"{F(end - fade)}%{{opacity:1;transform:scale(1)}}" +
                $"{F(end)}%{{opacity:0;transform:scale(1)}}" +
                "100%{opacity:0;transform:scale(1.08)}}");
        }

        return css.ToString();
    }

    private static string GetSlideStyle(int cardIndex, int photoIndex, int photoCount)
    {
        if (photoCount < 2)
        {
            return string.Empty;
        }

        return $"animation: sf-{cardIndex}-{photoIndex} {photoCount * 5}s linear infinite; animation-delay: {cardIndex * 170}ms;";
    }

    private static string F(double value) => value.ToString("F3", CultureInfo.InvariantCulture);

    private void OpenRestaurant(RestaurantVO restaurant)
    {
        NavigationManager.NavigateTo($"/Explore/{restaurant.Id}");
    }


    private void StartBooking(RestaurantVO restaurant)
    {
        NavigationManager.NavigateToBooking(restaurant: restaurant);
    }
}