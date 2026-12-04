using Data.VO.Restaurant;

namespace Data.Search;

public class RestaurantSH : Pagination
{
    public CuisineVO Cuisine { get; set; }
    public string? Price { get; set; }

    public virtual RestaurantOwnerVO Owner { get; set; }
}
