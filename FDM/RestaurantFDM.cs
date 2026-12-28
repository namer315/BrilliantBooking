using Business;
using Data.DAO;
using Data.DTO;
using Data.DTO.Common;
using Data.Search;
using Data.VO.Location;
using Data.VO.Restaurant;
using System;
using System.Collections.Generic;
using System.Text;

namespace FDM;

public class RestaurantFDM
{
    private RestaurantBE _be = new();

    public virtual async Task<RestaurantVO> GetRestaurantBy(Guid id)
        => await new RestaurantDAO().GetRestaurantBy(id);

    public virtual async Task<RestaurantVO> GetRestaurantForDisplayBy(Guid id)
        => await _be.GetRestaurantForDisplayBy(id);

    public virtual async Task<RestaurantPhotoVO> GetRestaurantPhotoBy(Guid id)
        => await _be.GetRestaurantPhotoBy(id);

    public async Task<RestaurantVO> GetNew() 
        => await _be.GetNew();

    public virtual async Task<IList<RestaurantVO>> GetRestaurantLsitBy(RestaurantSH search)
        => await _be.GetRestaurantLsitBy(search);

    public virtual async Task<IList<RestaurantVO>> GetRestaurantLsitBy(
        RestaurantSH search,
        CancellationToken cancellationToken)
        => await _be.GetRestaurantLsitBy(search, cancellationToken);

    public async Task<RestaurantVO> Persist(RestaurantVO restaurant)
        => await _be.Persist(restaurant);

    public void AddPhotos(RestaurantVO restaurant, IEnumerable<FileDTO> files)
        => _be.AddPhotos(restaurant, files);

    public void RemovePhoto(RestaurantVO restaurant, int index)
        => _be.RemovePhoto(restaurant, index);

    public void RebindPhotoSequence(RestaurantVO restaurant)
        => _be.RebindPhotoSequence(restaurant);

    public async Task<IList<CountryVO>> GetCountryList()
        => await new CountryBE().GetList();

    public async Task<IList<CityVO>> GetCityList(Guid countryId)
        => await new CityBE().GetByCountry(countryId);

    public virtual async Task<IList<CuisineVO>> GetCuisineList()
        => await new CuisineBE().GetList();

    public async Task AddNewCuisineToRestaurant(RestaurantVO restaurant , IList<CuisineVO> cuisineList , string name)
        => await _be.AddNewCuisineToRestaurant(restaurant ,cuisineList, name);

    public async Task<CityVO> GetCityBy(GeoLocationDTO geoLocation)
        => await new CountryBE().GetCityBy(geoLocation);

}
