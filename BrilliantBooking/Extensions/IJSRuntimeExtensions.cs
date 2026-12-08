using Microsoft.JSInterop;

namespace BrilliantBooking.Extensions;

public static class IJSRuntimeExtensions
{
    public static async ValueTask RefreshReserveIconsAsync(
        this IJSRuntime jsRuntime ,
        CancellationToken disposalToken ,
        ILogger logger)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync("refreshReserveIcons" , disposalToken);
        }
        catch (OperationCanceledException ex) when (disposalToken.IsCancellationRequested)
        {
            logger.LogDebug(ex , "Icon refresh canceled because the component was disposed.");
        }
        catch (JSDisconnectedException ex)
        {
            logger.LogDebug(ex , "Icon refresh stopped because the browser circuit disconnected.");
        }
    }

    public static ValueTask SetCookieAsync(
        this IJSRuntime jsRuntime ,
        string name ,
        string value ,
        int days = 30)
    {
        return jsRuntime.InvokeVoidAsync("setCookie" , name , value , days);
    }

    public static ValueTask RemoveCookieAsync(this IJSRuntime jsRuntime , string name)
    {
        return jsRuntime.InvokeVoidAsync("removeCookie" , name);
    }

    public static async Task<string> GetUserTimeZoneAsync(this IJSRuntime js)
    {
        return await js.InvokeAsync<string>(
            "timeZoneHelper.getTimeZone");
    }
    public static async Task<TimeZoneInfo> GetUserTimeZoneInfoAsync(this IJSRuntime js)
    {

        string timeZoneId = await js.InvokeAsync<string>(
            "timeZoneHelper.getTimeZone"); ;
       return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
    }

    /// UTC -> User Local Time
    public static async Task<DateTime> UtcToUserTimeAsync(this DateTime utcDateTime , IJSRuntime js)
    {
        var timeZoneId = await GetUserTimeZoneAsync(js);

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

        return TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utcDateTime , DateTimeKind.Utc) ,
            timeZone);
    }

    /// User Local Time -> UTC
    public static async Task<DateTime> UserTimeToUtcAsync(this DateTime localDateTime , IJSRuntime js)
    {
        var timeZoneId = await GetUserTimeZoneAsync(js);

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);

        return TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localDateTime , DateTimeKind.Unspecified) ,
            timeZone);
    }

    /// User Local Date + Time -> UTC
    public static Task<DateTime> UserTimeToUtcAsync(this DateTime localDate , TimeSpan time , IJSRuntime js)
    {
        return UserTimeToUtcAsync(localDate.Date.Add(time) , js);
    }
}
