using BrilliantBooking.Common;
using BrilliantBooking.Extensions;
using Data.Common;
using Data.DTO;
using Data.VO.Location;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.JSInterop;

namespace BrilliantBooking.Services;

public class BookingUiStateService
{
    public string View { get; private set; } = "explore";
    public bool IsDark { get; private set; }
    public bool MobileMenuOpen { get; private set; }
    public bool LocationModalOpen { get; private set; }
    public bool FavoritesOnly { get; private set; }
    public HashSet<int> Favorites { get; } = new();
    public bool GuidFavoritesOnly { get; private set; }
    public HashSet<Guid> GuidFavorites { get; } = new();

    public event Action? Changed;
        
    public void SetView(string view)
    {
        View = view;
        MobileMenuOpen = false;
        Notify();
    }

    public void ToggleTheme()
    {
        IsDark = !IsDark;
        Notify();
    }

    public void ToggleMobileMenu()
    {
        MobileMenuOpen = !MobileMenuOpen;
        Notify();
    }

    public void ToggleLocationModal()
    {
        //LocationModalOpen = !LocationModalOpen;
        //Notify();
    }

    public void SetLocation(string location)
    {
        //Location = location;
        //LocationModalOpen = false;
        Notify();
    }

    public void ToggleFavoritesOnlyFilter()
    {
        FavoritesOnly = !FavoritesOnly;
        Notify();
    }

    public void ToggleGuidFavoritesOnlyFilter()
    {
        GuidFavoritesOnly = !GuidFavoritesOnly;
        Notify();
    }

    public void ToggleFavorite(int restaurantId)
    {
        if (!Favorites.Add(restaurantId))
        {
            Favorites.Remove(restaurantId);
        }
        Notify();
    }

    public void ToggleGuidFavorite(Guid restaurantId)
    {
        if (!GuidFavorites.Add(restaurantId))
        {
            GuidFavorites.Remove(restaurantId);
        }
        Notify();
    }

    public async Task InitializeGuidFavoritesAsync(IJSRuntime js)
    {
        try
        {
            string[] values = await js.InvokeAsync<string[]>("tableauFavorites.get");
            GuidFavorites.Clear();
            foreach (string value in values ?? Array.Empty<string>())
            {
                if (Guid.TryParse(value , out Guid id))
                {
                    GuidFavorites.Add(id);
                }
            }
            Notify();
        }
        catch (JSException)
        {
            // Local persistence is optional; in-memory favorites remain usable.
        }
    }

    public async Task PersistGuidFavoritesAsync(IJSRuntime js)
    {
        try
        {
            await js.InvokeVoidAsync(
                "tableauFavorites.set",
                GuidFavorites.Select(id => id.ToString()).ToArray());
        }
        catch (JSException)
        {
            // Local persistence is optional; in-memory favorites remain usable.
        }
    }

    private void Notify() => Changed?.Invoke();

}
