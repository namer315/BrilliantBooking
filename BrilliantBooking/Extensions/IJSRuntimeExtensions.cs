using Data.Common;
using Data.DTO.Common;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.JSInterop;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BrilliantBooking.Extensions;

public static class IJSRuntimeExtensions
{
    /// Protects the sign-in payload and stores it in the remember-me cookie.
    public static ValueTask SetCookieAsync<T>(
        this IJSRuntime js ,
        string name ,
        T obj ,
        IDataProtectionProvider dataProtectionProvider ,
        int days = 30)
    {
        var protector = dataProtectionProvider.CreateProtector(name);
        var json = JsonSerializer.Serialize(obj);
        var protectedCredentials = protector.Protect(json);
        var cookieValue = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(protectedCredentials));

        return js.SetCookieAsync(name , cookieValue , days);
    }
    public static async Task<T?> GetCookieAsync<T>(
        this IJSRuntime js ,
        string name ,
        IDataProtectionProvider dataProtectionProvider)
    {
        var cookieValue = await js.InvokeAsync<string?>("getCookie" , name);
        if (string.IsNullOrEmpty(cookieValue))
        {
            return default;
        }

        try
        {
            var protectedCredentials = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(cookieValue));
            var protector = dataProtectionProvider.CreateProtector(name);
            var json = protector.Unprotect(protectedCredentials);

            return JsonSerializer.Deserialize<T>(json);
        }
        catch (FormatException)
        {
            // Cookie value is not valid Base64Url.
            return default;
        }
        catch (CryptographicException)
        {
            // Cookie was tampered with, or the protection key changed.
            return default;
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

    public static async Task<GeoLocationDTO> GetLocationAsync(this IJSRuntime js, bool highAccuracy = true)
    {
        return await js.InvokeAsync<GeoLocationDTO>("geoLocator.locate", highAccuracy);
    }

    public static async Task<GeoAddressDTO> GetAddressAsync(this IJSRuntime js, double latitude, double longitude)
    {
        return await js.InvokeAsync<GeoAddressDTO>("geoLocator.reverseGeocode", latitude, longitude);
    }

    public static async Task<IPLocationDTO> GetIpLocationAsync(this IJSRuntime js)
    {
        var location = await js.InvokeAsync<GeoLocationDTO>("geoLocator.getIpLocation");
        return location.Ip!;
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
