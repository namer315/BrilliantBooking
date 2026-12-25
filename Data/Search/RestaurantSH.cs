using Data.VO.Location;
using Data.VO.Restaurant;

namespace Data.Search;

public class RestaurantSH : Pagination
{
    public CuisineVO Cuisine { get; set; }
    public string? Price { get; set; }
    public string? LocationText { get; set; }
    public decimal? MinRating { get; set; }
    public bool OutdoorSeating { get; set; }
    public bool Accessibility { get; set; }
    public string? DietaryNeeds { get; set; }
    public string? DiningOccasion { get; set; }
    public string? Sort { get; set; }

    public RestaurantOwnerVO Owner { get; set; }
    public CityVO City { get; set; }

    public Action OnChange { get; set; }
}
