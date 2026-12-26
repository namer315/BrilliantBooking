using BrilliantBooking.Extensions;
using Data.VO.Restaurant;
using FDM;

namespace BrilliantBooking.Components.Pages;

public partial class PageExplore
{
    private RestaurantFDM _fdm = new();
    private RestaurantVO Restaurant;
    private readonly List<string> _imageSources = [];
    private CancellationTokenSource? _carouselCancellation;
    private Task? _carouselTask;
    private int _activeImageIndex;
    private string _tab = "overview";

    private string CurrentImageSrc => _imageSources[_activeImageIndex];

    private string PriceText => Restaurant is null ? string.Empty : new('$', Math.Clamp(Restaurant.PriceLevel, 1, 4));

    private string MapsUrl => $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(Restaurant?.Address ?? string.Empty)}";

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        try
        {
            var id = GetEntityId();
            Restaurant = id is null
                ? null
                : await _fdm.GetRestaurantForDisplayBy(id.Value).ShowProcessing(this);
        }
        catch (Exception ex)
        {
            Restaurant = null;
            ShowException(ex);
        }

        UpdateImageSources();
    }

    private void UpdateImageSources()
    {
        var imageSources = BuildImageSources();

        if (_imageSources.SequenceEqual(imageSources))
        {
            return;
        }

        _imageSources.Clear();
        _imageSources.AddRange(imageSources);
        _activeImageIndex = Math.Clamp(_activeImageIndex, 0, Math.Max(0, _imageSources.Count - 1));
        //RestartCarousel();
    }

    private List<string> BuildImageSources()
    {
        if (Restaurant is null)
        {
            return [];
        }

        var imageSources = Restaurant.PhotoList
            .Where(photo => photo.Id != Guid.Empty)
            .Select(photo => $"/api/restaurants/photos/{photo.Id}")
            .ToList();

        if (imageSources.Count == 0 && !string.IsNullOrWhiteSpace(Restaurant.ImageUrl))
        {
            imageSources.Add(Restaurant.ImageUrl);
        }

        return imageSources;
    }

    private void ShowPreviousImage()
    {
        if (_imageSources.Count < 2)
        {
            return;
        }

        _activeImageIndex = (_activeImageIndex - 1 + _imageSources.Count) % _imageSources.Count;
    }

    private void ShowNextImage()
    {
        if (_imageSources.Count < 2)
        {
            return;
        }

        _activeImageIndex = (_activeImageIndex + 1) % _imageSources.Count;
    }

    private void SelectImage(int imageIndex)
    {
        if (imageIndex >= 0 && imageIndex < _imageSources.Count)
        {
            _activeImageIndex = imageIndex;
        }
    }

    private void SwitchTab(string tab) => _tab = tab;

    private void ReserveRestaurant()
    {
        if (Restaurant is not null)
        {
            NavigationManager.NavigateToBooking(restaurant: Restaurant);
        }
    }

    private void RestartCarousel()
    {
        StopCarousel();

        if (_imageSources.Count > 1)
        {
            _carouselCancellation = new CancellationTokenSource();
            _carouselTask = RotateImagesAsync(_carouselCancellation.Token);
        }
    }

    private async Task RotateImagesAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await InvokeAsync(ShowNextImage);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void StopCarousel()
    {
        _carouselCancellation?.Cancel();
        _carouselCancellation?.Dispose();
        _carouselCancellation = null;
        _carouselTask = null;
    }

    public override void Dispose()
    {
        StopCarousel();
        base.Dispose();
    }
}
