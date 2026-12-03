using BrilliantBooking.Extensions;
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
public partial class PageExploreList : IDisposable
{
    private RestaurantFDM _fdm = new();
    private RestaurantSH Search = new();
    private IList<RestaurantVO> RestaurantLsit = new List<RestaurantVO>();
    private LocationDTO? UserLocation;
    private readonly Dictionary<int, int> _imageIndexes = new();
    private int _activeCard;
    private System.Threading.Timer? _slideshowTimer;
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
            _slideshowTimer = new System.Threading.Timer(_ => _ = InvokeAsync(AdvanceSlideshow), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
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
        _imageIndexes.Clear();
        _activeCard = 0;
    }

    private void AdvanceSlideshow()
    {
        if (RestaurantLsit.Count == 0)
        {
            return;
        }

        var cardIndex = _activeCard % RestaurantLsit.Count;
        var photoCount = GetPhotos(RestaurantLsit[cardIndex]).Count;
        if (photoCount > 1)
        {
            _imageIndexes[cardIndex] = (_imageIndexes.GetValueOrDefault(cardIndex) + 1) % photoCount;
        }

        _activeCard = (cardIndex + 1) % RestaurantLsit.Count;
        StateHasChanged();
    }

    public void Dispose()
    {
        _slideshowTimer?.Dispose();
    }

    public async void Reset()
    {
        Search.Text = string.Empty;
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

    private int GetActivePhotoIndex(int cardIndex, int photoCount)
    {
        return _imageIndexes.GetValueOrDefault(cardIndex) % photoCount;
    }

    private void OpenRestaurant(RestaurantVO restaurant)
    {
        NavigationManager.NavigateTo($"/Explore/{restaurant.Id}");
    }


    private void StartBooking(RestaurantVO restaurant)
    {
        NavigationManager.NavigateToBooking(restaurant: restaurant);
    }
}