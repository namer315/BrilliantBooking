using Data.Search;
using Data.VO.Restaurant;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace Data.DAO;

public class RestaurantPhotoDAO : NHibernateRepository
{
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
}
