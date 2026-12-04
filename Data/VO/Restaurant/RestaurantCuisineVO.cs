namespace Data.VO.Restaurant;

/// <summary>
/// Join entity linking a restaurant to a cuisine (many-to-many).
/// </summary>
public class RestaurantCuisineVO : EntityBase
{
    public virtual RestaurantVO Restaurant { get; set; } = null!;
    public virtual CuisineVO Cuisine { get; set; } = null!;
}

public class RestaurantCuisineMap : EntityWithIdMapping<RestaurantCuisineVO>
{
    public RestaurantCuisineMap()
    {
        References(x => x.Restaurant, "Restaurant").Not.Nullable().Index("IX_RestaurantCuisines_RestaurantId");
        References(x => x.Cuisine, "Cuisine").Not.Nullable().Not.LazyLoad().Index("IX_RestaurantCuisines_CuisineId");
    }
}
