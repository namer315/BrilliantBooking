using Data.Managers;
using Data.Search;
using Data.VO.Restaurant;
using NHibernate;
using System.Collections;

namespace Data.DAO;

public sealed class RestaurantDAO : NHibernateRepository
{
    public async Task<IList> GetRestaurantBy(string slug)
    {
        IQuery q = Session.CreateQuery(@"
            FROM RestaurantVO restaurant 
            WHERE restaurant.Slug = :slug
			")
            .SetParameter("slug" , slug);

        return await q.ListAsync();
    }
	public async Task<RestaurantVO> GetRestaurantBy(Guid id)
	{
		IQuery q = Session.CreateQuery(@"
			FROM RestaurantVO restaurant 
			WHERE restaurant.Id = :id
			")
			.SetParameter("id" , id)
			.SetMaxResults(1);

		RestaurantVO restaurant = await q.UniqueResultAsync<RestaurantVO>();

		if (restaurant != null)
		{
			await InitializeForBookingAsync(restaurant);
		}

		return restaurant;
	}

	public async Task InitializeForBookingAsync(RestaurantVO restaurant)
	{
		if (restaurant is null)
		{
			return;
		}

		await NHibernateUtil.InitializeAsync(restaurant.FloorList);
		await NHibernateUtil.InitializeAsync(restaurant.CuisineList);
		await NHibernateUtil.InitializeAsync(restaurant.PhotoList);
		await NHibernateUtil.InitializeAsync(restaurant.OpeningHourList);

		foreach (var floor in restaurant.FloorList)
		{
			await NHibernateUtil.InitializeAsync(floor.TableList);
		}
	}

    public async Task<IList> GetRestaurantListBy(RestaurantSH search)
    {
        IList<string> conditions = new List<string>();
        IList<(string , object)> parameters = new List<(string , object)>();

        if (search.Owner != null)
        {
            conditions.Add("owner.Id = :ownerId");
            parameters.Add(("ownerId" , search.Owner.Id));
        }
        if (search.City  is not null)
        {
            conditions.Add("city.Id = :cityId");
            parameters.Add(("cityId" , search.City.Id));
        }

        if (!string.IsNullOrEmpty(search.Text))
        {
            conditions.Add("restaurant.Name like :text");
            parameters.Add(("text" , $"%{search.Text}%"));
        }
        if(search.Cuisine is not null)
        {
            conditions.Add(@"EXISTS (
                SELECT rc.Id
                FROM RestaurantCuisineVO rc
                    LEFT JOIN rc.Restaurant rs
                    LEFT JOIN rc.Cuisine cuisine
                WHERE rs.Id = restaurant.Id
                  AND cuisine.Id = :cuisineId)");
            parameters.Add(("cuisineId" , search.Cuisine.Id));
        }

        string where = conditions.Count > 0
            ? "WHERE " + string.Join(" AND " , conditions)
            : string.Empty;

        string query = $@"
            SELECT 
                restaurant.Id, restaurant.Name,  restaurant.Location, restaurant.Address,
                restaurant.Badge, restaurant.Description, restaurant.Parking, restaurant.PriceLevel,
                owner.Id, owner.Name
                
            FROM RestaurantVO restaurant
                LEFT JOIN restaurant.Owner owner
                LEFT JOIN restaurant.City city
            {where}
            ORDER BY restaurant.Name
        ";

        return await RunHQLAsync(query, parameters, search, (q) => {
            q.SetCacheable(true);
        });
    }

    public async Task<IList> GetResturantList()
    {
        IQuery q = Session.CreateQuery(@"
            SELECT restaurant.Id, restaurant.Name
            FROM RestaurantVO restaurant 
                LEFT JOIN restaurant.Owner owner
            WHERE owner.Id = :ownerId
			")
            .SetParameter("ownerId" , UserSessionManager.CurrentUser.Owner.Id);

        return await q.ListAsync();
    }
}
