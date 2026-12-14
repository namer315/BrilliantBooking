using BrilliantBooking.Common;
using BrilliantBooking.Extensions;
using Data.DTO;
using Data.VO.Location;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.JSInterop;
using System.Threading.Channels;

namespace BrilliantBooking.Services;

public class SiteService
{

    private IJSRuntime _js { get; set; }
    private IDataProtectionProvider _dataProtectionProvider;

    public bool LocationModalOpen { get; private set; }

    public CityVO City { get; private set; }
    private static string cityCookie = "city";
    public string Location //{ get; private set; } = "Cape Town, SA";
        => City is not null ? $"{City.Name}, {City.Country.CountryCode}" : "Select Location";
    public HashSet<int> Favorites { get; } = new();

    private bool IsInitialized { get; set; } = false;
    public event Action? Changed;
    public Action? OnSearch;

    public SiteService(IJSRuntime js , IDataProtectionProvider dataProtectionProvider)
    {
        _js = js;
        _dataProtectionProvider = dataProtectionProvider;
        _ = Init();
    }

    private async Task Init()
    {
        try
        {
            if(IsInitialized)
                return;

            IsInitialized = true;
            //City ??= await _js.GetCookieAsync<CityVO>(cityCookie , _dataProtectionProvider);
            if (City is not null)
                return;

            CityVO city;

            var cityDto = await _js.GetCookieAsync<CityDTO>(cityCookie , _dataProtectionProvider);
            if (cityDto is null)
            {
                city = await SiteHelper.GetCity(_js , throwException: false);
                SetCity(city);
                return;
            }

            city = ToVO(cityDto);
            SetCity(city , false);
        }
        catch(Exception ex)
        {

        }
    }


    private void Notify() => Changed?.Invoke();

    internal void SetCity(CityVO city, bool setCookie = true)
    {
        if (city is null || city.Id == City?.Id)
            return;

        City = city;
        //Location = $"{city.Name}, {city.Country.CountryCode}";

        Notify();
        OnSearch?.Invoke();

        if (setCookie)
        {
            _ = _js.SetCookieAsync(cityCookie , ToDTO(city) , _dataProtectionProvider);
        }
    }
    private static CityDTO ToDTO(CityVO city) => new()
    {
        Id = city.Id ,
        Name = city.Name ,
        Country = new CountryDTO
        {
            Id = city.Country.Id ,
            Name = city.Country.Name ,
            CountryCode = city.Country.CountryCode
        }
    };

    private static CityVO ToVO(CityDTO dto) => new()
    {
        Id = dto.Id ,
        Name = dto.Name ,
        CityCode = string.Empty ,
        Country = new CountryVO
        {
            Id = dto.Country.Id ,
            Name = dto.Country.Name ,
            CountryCode = dto.Country.CountryCode
        }
    };


    public void ToggleLocationModal()
    {
        LocationModalOpen = !LocationModalOpen;
        Notify();
    }
}
