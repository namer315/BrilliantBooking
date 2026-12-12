using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.DTO.Common;
using Data.VO.Location;
using FDM;
using Microsoft.JSInterop;

namespace BrilliantBooking.Common;

public class SiteHelper
{
    private static SiteFDM _fdm = new();
    public static async Task<CityVO> GetCity(IJSRuntime js, Action<GeoLocationDTO> OnLocation = null , bool throwException = false)
    {
        try
        {
            GeoLocationDTO geoLocation = await js.GetLocationAsync();

            /*if (geoLocation.LocationError is not null)
            {
                switch (geoLocation.LocationError.Code)
                {
                    case 1:
                        throw new Exception("Location permission denied. Please allow location access to detect your city.");
                        break;
                    case 2:
                        throw new Exception("Your position is unavailable. Please try again.");
                        break;
                    case 3:
                        throw new Exception("Location request timed out. Please try again.");
                        break;
                    default:
                        throw new Exception(geoLocation.LocationError.Message ?? "Unable to detect your location.");
                        break;
                }
                return null;
                //throw new Exception(geoLocation.LocationError.Message ?? "Unable to detect your location.");
            }*/

            geoLocation.Address = await js.GetAddressAsync(geoLocation.Latitude , geoLocation.Longitude);
            OnLocation?.Invoke(geoLocation);

            CityVO city = await _fdm.GetCityBy(geoLocation);

            return city;
        }
        catch (Exception ex)
        {
            //LocationStatus = "Unable to detect your location.";
            //message.ShowException(ex);
            if(throwException)
                throw ex;
        }

        return null;
    }
}
