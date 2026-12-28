using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.DTO.Common;
using Data.Extensions;
using Data.Search;
using Data.VO.Location;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Globalization;
using System.Text;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.Explore)]
[RouteAccess]
public partial class PageExploreList
{
    private readonly RestaurantFDM _fdm = new();
    private readonly BookingFDM _bookingFdm = new();
    private RestaurantSH Search = new();
    private IList<RestaurantVO> RestaurantLsit = new List<RestaurantVO>();
    private Dictionary<Guid, IReadOnlyList<TimeSpan>> _availability = new();
    private HashSet<Guid> _availabilityUnavailable = new();
    private bool _isSearching;
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _availabilityCts;
    private int _searchVersion;
    private int _availabilityVersion;
    private TimeZoneInfo? _availabilityZone;
    private bool IsLocating;
    private bool _showPreferences;
    private string LocationStatus = string.Empty;
    private string? _searchError;
    private GeoLocationDTO? GeoLocation;
    private DateOnly _searchDate = DateOnly.FromDateTime(DateTime.Today);
    private TimeOnly _searchTime = new(18, 0);
    private int _partySize = 2;

    public IList<CuisineVO> CuisineList = new List<CuisineVO>();

    public IReadOnlyList<(string Value, string Label)> Prices { get; } =
    [
        ("", "Any price"),
        ("$", "$"),
        ("$$", "$$"),
        ("$$$", "$$$"),
        ("$$$$", "$$$$")
    ];

    public IReadOnlyList<(string Value, string Label)> Ratings { get; } =
    [
        ("", "Any rating"),
        ("4.5", "4.5+"),
        ("4.0", "4.0+"),
        ("3.5", "3.5+")
    ];

    public IReadOnlyList<(string Value, string Label)> Occasions { get; } =
    [
        ("", "Any occasion"),
        ("date night", "Date night"),
        ("family", "Family meal"),
        ("business", "Business dinner"),
        ("celebration", "Celebration"),
        ("group dinner", "Group dinner")
    ];

    public IReadOnlyList<(string Value, string Label)> SortOptions { get; } =
    [
        ("recommended", "Recommended"),
        ("rating", "Highest rated"),
        ("price-low", "Price: low to high")
    ];

    [Inject] public BookingUiStateService UiState { get; set; } = null!;
    [Inject] public SiteService SiteService { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        Search.OnChange = async () => await InvokeAsync(StateHasChanged);
        Search.Sort = "recommended";
        try
        {
            CuisineList = await _fdm.GetCuisineList();
            CuisineList.AddAllPlaceholder();
        }
        catch (Exception ex)
        {
            CuisineList = new List<CuisineVO>();
            CuisineList.AddAllPlaceholder();
            _searchError = "Restaurant discovery is temporarily unavailable.";
            System.Diagnostics.Debug.WriteLine($"Cuisine loading failed: {ex.Message}");
        }

        SiteService.OnSearch = async () =>
        {
            Search.City = SiteService.City;
            await dgSearch();
        };

        if (SiteService.City is not null)
            Search.City = SiteService.City;

        await dgSearch();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && RendererInfo.IsInteractive)
        {
            UiState.Changed += OnUiStateChanged;
            await SiteService.InitializeAsync();
            await UiState.InitializeGuidFavoritesAsync(JS);
            StateHasChanged();
        }

        if (RendererInfo.IsInteractive
            && RestaurantLsit.Count > 0
            && !ReferenceEquals(_availabilityZone, TimeZoneInfo))
        {
            _ = LoadAvailabilityAsync(RestaurantLsit.Select(restaurant => restaurant.Id).ToArray());
        }
    }

    private void OnUiStateChanged() => InvokeAsync(StateHasChanged);

    private async Task SubmitSearch()
    {
        if (_searchDate < DateOnly.FromDateTime(DateTime.Today))
        {
            _searchError = "Choose today or a future date.";
            return;
        }

        if (_partySize is < 1 or > 8)
        {
            _searchError = "Choose a party size from 1 to 8 guests.";
            return;
        }

        _searchError = null;
        await dgSearch();
    }

    private async Task dgSearch(bool append = false)
    {
        if (_isSearching)
            return;

        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = new CancellationTokenSource();
        CancellationToken cancellationToken = _searchCts.Token;
        int searchVersion = ++_searchVersion;

        if (!append)
            Search.PageNumber = 1;

        _availabilityCts?.Cancel();
        _availabilityCts?.Dispose();
        _availabilityCts = null;
        _availabilityVersion++;

        _isSearching = true;
        _searchError = null;
        if (!append)
        {
            _availability = new Dictionary<Guid, IReadOnlyList<TimeSpan>>();
            _availabilityUnavailable.Clear();
        }

        try
        {
            IList<RestaurantVO> nextRestaurants =
                await _fdm.GetRestaurantLsitBy(Search, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (searchVersion != _searchVersion)
                return;

            if (append)
            {
                IList<RestaurantVO> combined = RestaurantLsit.ToList();
                foreach (RestaurantVO restaurant in nextRestaurants)
                {
                    if (!combined.Any(existing => existing.Id == restaurant.Id))
                        combined.Add(restaurant);
                }
                RestaurantLsit = combined;
            }
            else
            {
                RestaurantLsit = nextRestaurants;
            }

            _isSearching = false;
            await InvokeAsync(StateHasChanged);
            if (RendererInfo.IsInteractive)
            {
                _ = LoadAvailabilityAsync(nextRestaurants.Select(restaurant => restaurant.Id).ToArray());
            }
        }
        catch (OperationCanceledException)
        {
            if (searchVersion == _searchVersion)
                RestaurantLsit = append ? RestaurantLsit : new List<RestaurantVO>();
        }
        catch (Exception ex)
        {
            if (searchVersion == _searchVersion)
            {
                if (!append)
                    RestaurantLsit = new List<RestaurantVO>();
                _searchError = "Restaurant search could not be completed. Try the manual search again.";
            }
            System.Diagnostics.Debug.WriteLine($"Restaurant search failed: {ex.Message}");
        }
        finally
        {
            if (searchVersion == _searchVersion)
                _isSearching = false;
        }
    }

    private async Task LoadAvailabilityAsync(IReadOnlyList<Guid> restaurantIds)
    {
        Guid[] ids = restaurantIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (ids.Length == 0)
            return;

        _availabilityCts?.Cancel();
        _availabilityCts?.Dispose();
        _availabilityCts = new CancellationTokenSource();
        CancellationToken cancellationToken = _availabilityCts.Token;
        int availabilityVersion = ++_availabilityVersion;
        _availabilityZone = TimeZoneInfo;

        try
        {
            IReadOnlyDictionary<Guid, IList<TimeSpan>> availability =
                await _bookingFdm.GetAvailableStartTimesForRestaurants(
                ids,
                _searchDate,
                _partySize,
                TimeSpan.FromHours(1),
                TimeZoneInfo,
                cancellationToken).WaitAsync(TimeSpan.FromSeconds(5));

            cancellationToken.ThrowIfCancellationRequested();
            if (availabilityVersion != _availabilityVersion)
                return;

            foreach (Guid id in ids)
            {
                if (availability.TryGetValue(id, out IList<TimeSpan>? times))
                    _availability[id] = times.ToArray();
                else
                    _availabilityUnavailable.Add(id);
            }
        }
        catch (Exception ex) when (
            ex is OperationCanceledException
            or TimeoutException)
        {
            if (availabilityVersion == _availabilityVersion)
            {
                foreach (Guid id in ids)
                    _availabilityUnavailable.Add(id);
            }
        }
        catch
        {
            if (availabilityVersion == _availabilityVersion)
            {
                foreach (Guid id in ids)
                    _availabilityUnavailable.Add(id);
            }
        }

        if (availabilityVersion == _availabilityVersion)
            await InvokeAsync(StateHasChanged);
    }

    private async Task LoadMore()
    {
        if (_isSearching || Search.PageNumber >= Search.PageCount)
            return;

        Search.PageNumber++;
        await dgSearch(append: true);
    }

    public async Task Reset()
    {
        Search.Text = string.Empty;
        Search.LocationText = string.Empty;
        Search.City = null;
        Search.Cuisine = null!;
        Search.Price = string.Empty;
        Search.MinRating = null;
        Search.OutdoorSeating = false;
        Search.Accessibility = false;
        Search.DietaryNeeds = string.Empty;
        Search.DiningOccasion = string.Empty;
        Search.Sort = "recommended";
        _searchDate = DateOnly.FromDateTime(DateTime.Today);
        _searchTime = new TimeOnly(18, 0);
        _partySize = 2;
        _showPreferences = false;
        LocationStatus = string.Empty;
        Search.PageNumber = 1;
        await dgSearch();
    }

    private bool IsCuisineSelected(CuisineVO cuisine) =>
        cuisine.Id == (Search.Cuisine?.Id ?? Guid.Empty);

    private async Task SetCuisine(CuisineVO cuisine)
    {
        Search.Cuisine = cuisine.Id == Guid.Empty
            ? null!
            : CuisineList.FirstOrDefault(c => c.Id == cuisine.Id);

        await dgSearch();
    }

    private async Task OnPriceChanged(ChangeEventArgs e)
    {
        Search.Price = e.Value?.ToString();
        await dgSearch();
    }

    private async Task OnRatingChanged(ChangeEventArgs e)
    {
        Search.MinRating = decimal.TryParse(
            e.Value?.ToString(),
            out decimal rating)
                ? rating
                : null;
        await dgSearch();
    }

    private async Task OnOccasionChanged(ChangeEventArgs e)
    {
        Search.DiningOccasion = e.Value?.ToString();
        await dgSearch();
    }

    private async Task OnSortChanged(ChangeEventArgs e)
    {
        Search.Sort = e.Value?.ToString() ?? "recommended";
        await dgSearch();
    }

    private async Task OnOutdoorChanged(ChangeEventArgs e)
    {
        Search.OutdoorSeating = e.Value is bool value && value;
        await dgSearch();
    }

    private async Task OnAccessibilityChanged(ChangeEventArgs e)
    {
        Search.Accessibility = e.Value is bool value && value;
        await dgSearch();
    }

    private async Task OnDietaryChanged(ChangeEventArgs e)
    {
        Search.DietaryNeeds = e.Value?.ToString();
        await dgSearch();
    }

    private async Task OnLocationChanged(ChangeEventArgs e)
    {
        Search.LocationText = e.Value?.ToString() ?? string.Empty;
        Search.City = null!;
    }

    private async Task LocateMeAsync(bool highAccuracy = true)
    {
        if (IsLocating)
            return;

        IsLocating = true;
        LocationStatus = "Finding your location…";
        StateHasChanged();

        try
        {
            GeoLocation = await JS.GetLocationAsync(highAccuracy);
            GeoLocation.Address = await JS.GetAddressAsync(
                GeoLocation.Latitude,
                GeoLocation.Longitude);

            if (GeoLocation.IsFallback)
            {
                LocationStatus = "Approximate location via IP network. Manual search is available.";
            }
            else
            {
                LocationStatus = "Exact location located.";
            }

            CityVO city = await _fdm.GetCityBy(GeoLocation);
            if (city is not null)
            {
                Search.City = city;
                Search.LocationText = string.Empty;
                SiteService.SetCity(city);
            }
            else
            {
                Search.LocationText = GeoLocation.Address?.City
                    ?? GeoLocation.Address?.Area
                    ?? string.Empty;
            }

            await dgSearch();
        }
        catch (JSException ex)
        {
            LocationStatus = "Unable to detect your location.";
            ShowException(ex);
        }
        catch (Exception)
        {
            LocationStatus = "Location unavailable. Search by city or neighborhood instead.";
        }
        finally
        {
            IsLocating = false;
            StateHasChanged();
        }
    }

    public async Task ToggleFavorite(RestaurantVO restaurant)
    {
        UiState.ToggleGuidFavorite(restaurant.Id);
        await UiState.PersistGuidFavoritesAsync(JS);
        StateHasChanged();
    }

    private bool IsFavorite(RestaurantVO restaurant) =>
        UiState.GuidFavorites.Contains(restaurant.Id);

    private IEnumerable<RestaurantVO> GetDisplayedRestaurants()
    {
        IEnumerable<RestaurantVO> restaurants = RestaurantLsit;
        if (UiState.GuidFavoritesOnly)
            restaurants = restaurants.Where(r => UiState.GuidFavorites.Contains(r.Id));

        return restaurants;
    }

    private static List<string> GetPhotos(RestaurantVO restaurant)
    {
        return restaurant.PhotoList
            .Where(p => p.Id != Guid.Empty)
            .Select(p => $"/api/restaurants/photos/{p.Id}")
            .ToList();
    }

    private string PriceText(RestaurantVO restaurant) =>
        restaurant.PriceLevel is >= 1 and <= 4
            ? new string('$', restaurant.PriceLevel)
            : "Price not provided";

    private string CuisineText(RestaurantVO restaurant) =>
        string.IsNullOrWhiteSpace(restaurant.CuisineNames)
            ? "Cuisine not provided"
            : restaurant.CuisineNames;

    private IReadOnlyList<string> GetAmenities(RestaurantVO restaurant)
    {
        List<string> amenities = new();
        if (restaurant.OutdoorSeating)
            amenities.Add("Outdoor seating");
        if (restaurant.Accessibility)
            amenities.Add("Accessible");

        if (!string.IsNullOrWhiteSpace(restaurant.DietaryOptions))
        {
            amenities.AddRange(
                restaurant.DietaryOptions
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        return amenities.Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToList();
    }

    private IReadOnlyList<TimeSpan> GetCardTimes(RestaurantVO restaurant)
    {
        if (!_availability.TryGetValue(restaurant.Id, out IReadOnlyList<TimeSpan>? times))
            return Array.Empty<TimeSpan>();

        return times
            .Where(time => time >= _searchTime.ToTimeSpan())
            .Take(3)
            .ToList();
    }

    private string GetAvailabilityText(RestaurantVO restaurant)
    {
        if (_availabilityUnavailable.Contains(restaurant.Id))
            return "Live availability unavailable";

        if (_availability.TryGetValue(restaurant.Id, out IReadOnlyList<TimeSpan>? times))
            return times.Count == 0
                ? "No live times returned"
                : "Live availability";

        return "Availability not loaded";
    }

    private static string FormatTime(TimeSpan time)
    {
        DateTime value = DateTime.Today.Add(time);
        return value.ToString("h:mm tt");
    }

    private static string GetDateLabel(DateOnly date)
    {
        if (date == DateOnly.FromDateTime(DateTime.Today))
            return "Today";
        if (date == DateOnly.FromDateTime(DateTime.Today.AddDays(1)))
            return "Tomorrow";
        return date.ToString("ddd, MMM d");
    }

    private static string GetSlideshowCss(int cardIndex, int photoCount)
    {
        if (photoCount < 2)
            return string.Empty;

        double slot = 100d / photoCount;
        double fade = slot * .1;
        StringBuilder css = new();

        for (int photoIndex = 0; photoIndex < photoCount; photoIndex++)
        {
            double start = photoIndex * slot;
            double end = start + slot;
            css.Append($"@keyframes sf-{cardIndex}-{photoIndex}{{"
                + "0%{opacity:0;transform:scale(1.08)}"
                + $"{FormatPercentage(start)}%{{opacity:0;transform:scale(1.08)}}"
                + $"{FormatPercentage(start + fade)}%{{opacity:1;transform:scale(1.04)}}"
                + $"{FormatPercentage(end - fade)}%{{opacity:1;transform:scale(1)}}"
                + $"{FormatPercentage(end)}%{{opacity:0;transform:scale(1)}}"
                + "100%{opacity:0;transform:scale(1.08)}}");
        }

        return css.ToString();
    }

    private static string GetSlideStyle(int cardIndex, int photoIndex, int photoCount)
    {
        if (photoCount < 2)
            return string.Empty;

        return $"animation: sf-{cardIndex}-{photoIndex} {photoCount * 5}s linear infinite; animation-delay: {cardIndex * 170}ms;";
    }

    private static string FormatPercentage(double value) =>
        value.ToString("F3", CultureInfo.InvariantCulture);

    private void OpenRestaurant(RestaurantVO restaurant)
    {
        NavigationManager.NavigateTo($"/Explore/{restaurant.Id}");
    }

    private void StartBooking(RestaurantVO restaurant, TimeSpan? time = null)
    {
        TimeOnly? selectedTime = time.HasValue
            ? TimeOnly.FromTimeSpan(time.Value)
            : null;

        NavigationManager.NavigateToBooking(
            restaurant: restaurant,
            date: _searchDate,
            time: selectedTime,
            partySize: _partySize);
    }

    public override void Dispose()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _availabilityCts?.Cancel();
        _availabilityCts?.Dispose();
        UiState.Changed -= OnUiStateChanged;
        SiteService.OnSearch = null;
        base.Dispose();
    }
}
