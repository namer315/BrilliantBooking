using Data.Localization;
using Data.Services;
using Microsoft.JSInterop;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Layout.Private;

public partial class PrivateSiteHeader
{
    private sealed record MenuItem(string Title , string Href , string Icon , IReadOnlyList<MenuItem> Children);

    private static MenuItem Link(string title , string href , string icon) => new(title , href , icon , []);

    private static MenuItem Group(string title , string icon , params MenuItem[] children) => new(title , string.Empty , icon , children);

    private readonly List<MenuItem> _menuItems =
    [
        /*Link("Dashboard", "/admin", "fa-solid fa-chart-line"),
        Group("Reservations", "fa-solid fa-calendar-check",
            Link("Today", "/admin/reservations/today", string.Empty),
            Link("Upcoming", "/admin/reservations/upcoming", string.Empty),
            Link("Cancelled", "/admin/reservations/cancelled", string.Empty)),
        Group("Tables", "fa-solid fa-chair",
            Link("Floor Plan", "/admin/tables/floor-plan", string.Empty),
            Link("Manage Tables", "/admin/tables/manage", string.Empty)),
        Group("Reports", "fa-solid fa-chart-pie",
            Link("Sales", "/admin/reports/sales", string.Empty),
            Link("Occupancy", "/admin/reports/occupancy", string.Empty))*/

        Link(Resources.Dashboard, RouteUrlService.Url(NavigationRoutes.Dashboard), "fa-solid fa-chart-line"),
        Group(Resources.Restaurants, "fa-solid fa-utensils",
            Link(Resources.AddNewRestaurant, RouteUrlService.UrlNew(NavigationRoutes.Resturant), "fa-solid fa-plus"),
            Link(Resources.Restaurants, RouteUrlService.Url(NavigationRoutes.Resturant), "fa-solid fa-list"))
    ];

    private bool _mobileMenuOpen;
    private string _openSubmenu = string.Empty;
    private bool _disposed;

    protected override void OnInitialized()
    {
        UiState.Changed += OnStateChanged;
        Navigation.LocationChanged += OnLocationChanged;
    }

    private string CurrentPath => "/" + Navigation.ToBaseRelativePath(Navigation.Uri).Trim('/');

    private bool IsActive(string href) => string.Equals(CurrentPath , href , StringComparison.OrdinalIgnoreCase);

    private bool GroupActive(MenuItem group) => group.Children.Any(child => IsActive(child.Href));

    private void ToggleSubmenu(string title) =>
        _openSubmenu = _openSubmenu == title ? string.Empty : title;

    private static string NavClass(bool active) =>
        active ? "active" : "text-stone-600 dark:text-stone-300";

    private void ToggleMobileMenu() => _mobileMenuOpen = !_mobileMenuOpen;

    private async Task ToggleTheme()
    {
        UiState.ToggleTheme();
        await JavaScript.InvokeVoidAsync("setDarkMode" , UiState.IsDark);
    }

    private void OnStateChanged() => InvokeAsync(StateHasChanged);

    private void OnLocationChanged(object? sender , Microsoft.AspNetCore.Components.Routing.LocationChangedEventArgs e)
    {
        _mobileMenuOpen = false;
        _openSubmenu = string.Empty;
        InvokeAsync(StateHasChanged);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UiState.Changed -= OnStateChanged;
        Navigation.LocationChanged -= OnLocationChanged;
    }
}
