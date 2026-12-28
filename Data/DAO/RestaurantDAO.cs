using Data.DTO;
using Data.Managers;
using Data.Search;
using Data.VO.Restaurant;
using Data.VO.Operations;
using NHibernate;
using System.Collections;

namespace Data.DAO;

public class RestaurantDAO : NHibernateRepository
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

	public async Task<RestaurantVO> GetRestaurantForDisplayBy(Guid id)
	{
		IQuery q = Session.CreateQuery(@"
			FROM RestaurantVO restaurant
			WHERE restaurant.Id = :id
			")
			.SetParameter("id", id)
			.SetMaxResults(1);

		RestaurantVO restaurant = await q.UniqueResultAsync<RestaurantVO>();

		if (restaurant is not null)
		{
			await NHibernateUtil.InitializeAsync(restaurant.CuisineList);
			await NHibernateUtil.InitializeAsync(restaurant.ReviewList);

			IQuery photoQuery = Session.CreateQuery(@"
				SELECT photo.Id, photo.Sequence
				FROM RestaurantPhotoVO photo
				WHERE photo.Restaurant.Id = :id
				ORDER BY photo.Sequence
				")
				.SetParameter("id", id);

			IList photoRows = await photoQuery.ListAsync();
			restaurant.PhotoList = photoRows
				.Cast<object[]>()
				.Select(row => new RestaurantPhotoVO
				{
					Id = (Guid)row[0],
					Sequence = Convert.ToInt16(row[1]),
					Restaurant = restaurant
				})
				.ToList();
		}

		return restaurant;
	}

	public async Task<RestaurantVO> GetRestaurantForAvailabilityBy(Guid id)
	{
		IQuery q = Session.CreateQuery(@"
			FROM RestaurantVO restaurant
			WHERE restaurant.Id = :id
			")
			.SetParameter("id", id)
			.SetMaxResults(1);

		RestaurantVO restaurant = await q.UniqueResultAsync<RestaurantVO>();

		if (restaurant is not null)
		{
			await NHibernateUtil.InitializeAsync(restaurant.OpeningHourList);
			await NHibernateUtil.InitializeAsync(restaurant.FloorList);

			foreach (FloorVO floor in restaurant.FloorList)
			{
				await NHibernateUtil.InitializeAsync(floor.TableList);
			}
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
		await NHibernateUtil.InitializeAsync(restaurant.ReviewList);

		foreach (var floor in restaurant.FloorList)
		{
			await NHibernateUtil.InitializeAsync(floor.TableList);
		}
	}

    public virtual async Task<IList> GetRestaurantListBy(RestaurantSH search)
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
            conditions.Add(@"(
                lower(restaurant.Name) like :text
                OR restaurant.Name like :text
                OR lower(restaurant.Location) like :text
                OR lower(restaurant.Address) like :text
                OR lower(restaurant.Description) like :text
                OR lower(restaurant.Badge) like :text
                OR EXISTS (
                    SELECT 1
                    FROM RestaurantCuisineVO rc
                    LEFT JOIN rc.Cuisine cuisine
                    WHERE rc.Restaurant = restaurant
                      AND lower(cuisine.Name) like :text
                ))");
            parameters.Add(("text" , $"%{search.Text}%"));
        }
        if (!string.IsNullOrWhiteSpace(search.LocationText))
        {
            conditions.Add(@"(
                lower(restaurant.Location) like :locationText
                OR lower(restaurant.Address) like :locationText
                OR lower(city.Name) like :locationText
            )");
            parameters.Add(("locationText" , $"%{search.LocationText.Trim().ToLowerInvariant()}%"));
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
        if (!string.IsNullOrWhiteSpace(search.Price))
        {
            int? priceLevel = search.Price switch
            {
                "$" => 1,
                "$$" => 2,
                "$$$" => 3,
                "$$$$" => 4,
                _ => null
            };

            if (priceLevel.HasValue)
            {
                conditions.Add("restaurant.PriceLevel = :priceLevel");
                parameters.Add(("priceLevel" , (short)priceLevel.Value));
            }
        }
        if (search.MinRating.HasValue)
        {
            conditions.Add("restaurant.Rating >= :minRating");
            parameters.Add(("minRating" , search.MinRating.Value));
        }
        if (search.OutdoorSeating)
        {
            conditions.Add("restaurant.OutdoorSeating = true");
        }
        if (search.Accessibility)
        {
            conditions.Add("restaurant.Accessibility = true");
        }
        if (!string.IsNullOrWhiteSpace(search.DietaryNeeds))
        {
            conditions.Add("lower(restaurant.DietaryOptions) like :dietaryNeeds");
            parameters.Add(("dietaryNeeds" , $"%{search.DietaryNeeds.Trim().ToLowerInvariant()}%"));
        }
        if (!string.IsNullOrWhiteSpace(search.DiningOccasion))
        {
            conditions.Add(@"(
                lower(restaurant.Description) like :occasion
                OR lower(restaurant.Badge) like :occasion
                OR lower(restaurant.DietaryOptions) like :occasion
            )");
            parameters.Add(("occasion" , $"%{search.DiningOccasion.Trim().ToLowerInvariant()}%"));
        }

        string where = conditions.Count > 0
            ? "WHERE " + string.Join(" AND " , conditions)
            : string.Empty;

        string order = search.Sort switch
        {
            "rating" => "ORDER BY restaurant.Rating DESC, restaurant.Name, restaurant.Id",
            "price-low" => "ORDER BY restaurant.PriceLevel, restaurant.Name, restaurant.Id",
            "recommended" => "ORDER BY restaurant.Name, restaurant.Id",
            _ => "ORDER BY restaurant.Name, restaurant.Id"
        };

        string query = $@"
            SELECT restaurant
            FROM RestaurantVO restaurant
                LEFT JOIN restaurant.Owner owner
                LEFT JOIN restaurant.City city
            {where}
            {order}
        ";

        IList<RestaurantVO> typedResult = await RunHQLAsync<RestaurantVO>(query, parameters, search);
        return typedResult.ToArray();
        /*return await RunHQLAsync(query, parameters, search, (q) => {
            q.SetCacheable(true);
        });*/
    }

    public virtual async Task<IList> GetRestaurantListBy(
        RestaurantSH search,
        CancellationToken cancellationToken)
    {
        if (cancellationToken == CancellationToken.None)
        {
            return await GetRestaurantListBy(search);
        }

        IList<string> conditions = new List<string>();
        IList<(string, object)> parameters = new List<(string, object)>();

        if (search.Owner != null)
        {
            conditions.Add("owner.Id = :ownerId");
            parameters.Add(("ownerId", search.Owner.Id));
        }
        if (search.City is not null)
        {
            conditions.Add("city.Id = :cityId");
            parameters.Add(("cityId", search.City.Id));
        }

        if (!string.IsNullOrEmpty(search.Text))
        {
            conditions.Add(@"(
                lower(restaurant.Name) like :text
                OR restaurant.Name like :text
                OR lower(restaurant.Location) like :text
                OR lower(restaurant.Address) like :text
                OR lower(restaurant.Description) like :text
                OR lower(restaurant.Badge) like :text
                OR EXISTS (
                    SELECT 1
                    FROM RestaurantCuisineVO rc
                    LEFT JOIN rc.Cuisine cuisine
                    WHERE rc.Restaurant = restaurant
                      AND lower(cuisine.Name) like :text
                ))");
            parameters.Add(("text", $"%{search.Text}%"));
        }
        if (!string.IsNullOrWhiteSpace(search.LocationText))
        {
            conditions.Add(@"(
                lower(restaurant.Location) like :locationText
                OR lower(restaurant.Address) like :locationText
                OR lower(city.Name) like :locationText
            )");
            parameters.Add(("locationText", $"%{search.LocationText.Trim().ToLowerInvariant()}%"));
        }
        if (search.Cuisine is not null)
        {
            conditions.Add(@"EXISTS (
                SELECT rc.Id
                FROM RestaurantCuisineVO rc
                    LEFT JOIN rc.Restaurant rs
                    LEFT JOIN rc.Cuisine cuisine
                WHERE rs.Id = restaurant.Id
                  AND cuisine.Id = :cuisineId)");
            parameters.Add(("cuisineId", search.Cuisine.Id));
        }
        if (!string.IsNullOrWhiteSpace(search.Price))
        {
            int? priceLevel = search.Price switch
            {
                "$" => 1,
                "$$" => 2,
                "$$$" => 3,
                "$$$$" => 4,
                _ => null
            };

            if (priceLevel.HasValue)
            {
                conditions.Add("restaurant.PriceLevel = :priceLevel");
                parameters.Add(("priceLevel", (short)priceLevel.Value));
            }
        }
        if (search.MinRating.HasValue)
        {
            conditions.Add("restaurant.Rating >= :minRating");
            parameters.Add(("minRating", search.MinRating.Value));
        }
        if (search.OutdoorSeating)
        {
            conditions.Add("restaurant.OutdoorSeating = true");
        }
        if (search.Accessibility)
        {
            conditions.Add("restaurant.Accessibility = true");
        }
        if (!string.IsNullOrWhiteSpace(search.DietaryNeeds))
        {
            conditions.Add("lower(restaurant.DietaryOptions) like :dietaryNeeds");
            parameters.Add(("dietaryNeeds", $"%{search.DietaryNeeds.Trim().ToLowerInvariant()}%"));
        }
        if (!string.IsNullOrWhiteSpace(search.DiningOccasion))
        {
            conditions.Add(@"(
                lower(restaurant.Description) like :occasion
                OR lower(restaurant.Badge) like :occasion
                OR lower(restaurant.DietaryOptions) like :occasion
            )");
            parameters.Add(("occasion", $"%{search.DiningOccasion.Trim().ToLowerInvariant()}%"));
        }

        string where = conditions.Count > 0
            ? "WHERE " + string.Join(" AND ", conditions)
            : string.Empty;

        string order = search.Sort switch
        {
            "rating" => "ORDER BY restaurant.Rating DESC, restaurant.Name, restaurant.Id",
            "price-low" => "ORDER BY restaurant.PriceLevel, restaurant.Name, restaurant.Id",
            "recommended" => "ORDER BY restaurant.Name, restaurant.Id",
            _ => "ORDER BY restaurant.Name, restaurant.Id"
        };

        string query = $@"
            SELECT restaurant
            FROM RestaurantVO restaurant
                LEFT JOIN restaurant.Owner owner
                LEFT JOIN restaurant.City city
            {where}
            {order}
        ";

        IList<RestaurantVO> typedResult =
            await RunHQLAsync<RestaurantVO>(query, parameters, search, cancellationToken);
        return typedResult.ToArray();
    }

    public virtual async Task<IList<RestaurantAvailabilityDTO>> GetRestaurantsForAvailabilityBy(
        IReadOnlyList<Guid> restaurantIds)
    {
        if (restaurantIds is not { Count: > 0 })
        {
            return Array.Empty<RestaurantAvailabilityDTO>();
        }

        Guid[] ids = restaurantIds.Distinct().ToArray();
        ISession currentSession = GetSession();

        IQuery hoursQuery = currentSession.CreateQuery(@"
            SELECT restaurant.Id, hour.Day, hour.IsClosed, hour.OpenTime, hour.CloseTime
            FROM RestaurantVO restaurant
                JOIN restaurant.OpeningHourList hour
            WHERE restaurant.Id in (:restaurantIds)
        ").SetParameterList("restaurantIds", ids);

        IList hoursRows = await hoursQuery.ListAsync();
        Dictionary<Guid, RestaurantAvailabilityDTO> result = ids.ToDictionary(
            id => id,
            id => new RestaurantAvailabilityDTO { RestaurantId = id });

        foreach (object[] row in hoursRows)
        {
            Guid restaurantId = (Guid)row[0];
            if (!result.TryGetValue(restaurantId, out RestaurantAvailabilityDTO availability))
            {
                continue;
            }

            availability.Hours.Add(new RestaurantHourAvailabilityDTO
            {
                Day = (DayOfWeek)row[1],
                IsClosed = (bool)row[2],
                OpenTime = ConvertAvailabilityTime(row[3]),
                CloseTime = ConvertAvailabilityTime(row[4])
            });
        }

        IQuery tablesQuery = currentSession.CreateQuery(@"
            SELECT restaurant.Id, table.Id, table.GuestCount
            FROM RestaurantVO restaurant
                JOIN restaurant.FloorList floor
                JOIN floor.TableList table
            WHERE restaurant.Id in (:restaurantIds)
        ").SetParameterList("restaurantIds", ids);

        IList tableRows = await tablesQuery.ListAsync();
        foreach (object[] row in tableRows)
        {
            Guid restaurantId = (Guid)row[0];
            if (!result.TryGetValue(restaurantId, out RestaurantAvailabilityDTO availability))
            {
                continue;
            }

            availability.Tables.Add(new TableAvailabilityDTO
            {
                TableId = (Guid)row[1],
                Capacity = Convert.ToInt32(row[2])
            });
        }

        return result.Values.ToArray();
    }

    private static TimeSpan? ConvertAvailabilityTime(object value)
    {
        return value switch
        {
            null => null,
            TimeSpan time => time,
            TimeOnly time => time.ToTimeSpan(),
            DateTime dateTime => dateTime.TimeOfDay,
            _ => throw new InvalidCastException(
                $"Unsupported restaurant availability time type: {value.GetType().FullName}")
        };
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
