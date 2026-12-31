using Data.Managers;
using Data.Services;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Restaurant;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;

namespace BrilliantBooking.Extensions;

public static class NavigationExtensions
{
    public static void DefaultPage(this NavigationManager NavigationManager)
    {
        string uri = UserSessionManager.CurrentUser.Type switch
        {
            UserVO.UserType.Owner => RouteUrlService.Url(Data.VO.MenuVO.NavigationRoutes.Dashboard),
            _ => RouteUrlService.Url(Data.VO.MenuVO.NavigationRoutes.Explore)
        };

        NavigationManager.NavigateTo(uri , true);
    }

    public static void NavigateToBooking(
        this NavigationManager NavigationManager,
        Guid? id = null,
        RestaurantVO restaurant = null,
        BookingVO rebook = null,
        DateOnly? date = null,
        TimeOnly? time = null,
        int? partySize = null,
        bool edit = false)
    {
        IDictionary<string , string?> queryString = new Dictionary<string , string>();

        if (restaurant is not null)
            queryString["qR"] = restaurant.Id.ToString();
        else if(rebook is not null)
            queryString["qRB"] = rebook.Id.ToString();
        if (date.HasValue)
            queryString["qD"] = date.Value.ToString("yyyy-MM-dd");
        if (time.HasValue)
            queryString["qT"] = time.Value.ToString("HH:mm");
        if (partySize.HasValue)
            queryString["qP"] = partySize.Value.ToString();
        if (edit)
            queryString["qE"] = "1";

        string uri;
        if (id is null)
        {
            uri = RouteUrlService.UrlNew(Data.VO.MenuVO.NavigationRoutes.Booking, queryString);
        }
        else
            uri = RouteUrlService.Url(Data.VO.MenuVO.NavigationRoutes.Booking , id , queryString);

        NavigationManager.NavigateTo(uri , true);
    }

    public static void NavigateToStaffBooking(this NavigationManager navigationManager, RestaurantVO restaurant)
    {
        ArgumentNullException.ThrowIfNull(restaurant);
        var query = new Dictionary<string, string?>
        {
            ["qR"] = restaurant.Id.ToString(),
            ["qStaff"] = "1"
        };
        navigationManager.NavigateTo(RouteUrlService.UrlNew(Data.VO.MenuVO.NavigationRoutes.Booking, query), true);
    }
}
