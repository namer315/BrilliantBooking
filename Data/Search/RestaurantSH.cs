using Data.VO.Location;
using Data.VO.Restaurant;

namespace Data.Search;

public class RestaurantSH : Pagination
{
    public CuisineVO Cuisine { get; set; }
    public string? Price { get; set; }

    public RestaurantOwnerVO Owner { get; set; }
    public CityVO City { get; set; }

    public Action OnChange { get; set; }
}
