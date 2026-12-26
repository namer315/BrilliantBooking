using Data.Search;
using Data.VO.Restaurant;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NHibernate;

namespace Data.DAO;

public class RestaurantPhotoDAO : NHibernateRepository
{
    public virtual async Task<RestaurantPhotoVO> GetRestaurantPhotoBy(Guid id)
    {
        IQuery q = Session.CreateQuery(@"
            FROM RestaurantPhotoVO photo
            WHERE photo.Id = :id
            ")
            .SetParameter("id", id)
            .SetMaxResults(1);

        return await q.UniqueResultAsync<RestaurantPhotoVO>();
    }

    public virtual async Task<IList> GetRestaurantPhotos(RestaurantVO restaurant)
    {
        IList<string> conditions = new List<string>();
        IList<(string , object)> parameters = new List<(string , object)>();
        parameters.Add(("restaurantId", restaurant.Id));

        string query = $@"
            SELECT 
                photo.Id, photo.Photo, photo.Sequence
                
            FROM RestaurantPhotoVO photo
                LEFT JOIN photo.Restaurant restaurant
            WHERE 
                restaurant.Id = :restaurantId
            ORDER BY photo.Sequence
        ";

        return await RunHQLAsync(query , parameters, (q) => {
            q
            .SetMaxResults(5)
            .SetCacheable(true);
        });
    }

    public virtual async Task<IList> GetRestaurantPhotos(IList<RestaurantVO> restaurants)
    {
        if (restaurants is not { Count: > 0 })
        {
            return Array.Empty<object[]>();
        }

        string query = @"
            SELECT
                photo.Id, photo.Sequence, restaurant.Id
            FROM RestaurantPhotoVO photo
                LEFT JOIN photo.Restaurant restaurant
            WHERE restaurant.Id in (:restaurantIds)
            ORDER BY restaurant.Id, photo.Sequence
        ";

        ISession currentSession = GetSession();
        using ITransaction transaction = currentSession.BeginTransaction();
        IQuery q = currentSession.CreateQuery(query)
            .SetParameterList("restaurantIds", restaurants.Select(x => x.Id).ToArray())
            .SetCacheable(true);

        return await q.ListAsync();
    }
}
