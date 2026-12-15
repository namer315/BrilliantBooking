using Data.Search;
using Data.VO.Booking;
using Data.VO.Operations;
using NHibernate;

namespace Data.DAO;

public class ArrivalDAO : NHibernateRepository
{
    public virtual async Task<ArrivalVO> GetArrivalBy(Guid id)
    {
        IQuery query = Session.CreateQuery(@"
            SELECT arrival
            FROM ArrivalVO arrival
                LEFT JOIN arrival.Booking booking
            WHERE arrival.Id = :id
        ")
            .SetParameter("id" , id)
            .SetMaxResults(1);

        return await query.UniqueResultAsync<ArrivalVO>();
    }

    public virtual async Task<IList<ArrivalVO>> GetArrivalList(ArrivalSH search)
    {
        IList<string> conditionList = new List<string>();
        IList<(string , object)> parameterList = new List<(string , object)>();

        if (!string.IsNullOrEmpty(search.Text))
        {
            conditionList.Add("booking.Reference like :text");
            parameterList.Add(("text" , $"%{search.Text}%"));
        }

        if (search.StatusList is { Count: > 0 })
        {
            conditionList.Add("arrival.Status in (:StatusList)");
            parameterList.Add(("StatusList" , search.StatusList));
        }
        if (search.Restaurant is not null)
        {
            conditionList.Add("restaurant.Id = :restaurantId");
            parameterList.Add(("restaurantId" , search.Restaurant.Id));
        }

        string where = conditionList.Count > 0
            ? "WHERE " + string.Join(" AND " , conditionList)
            : string.Empty;

        string query = $@"
            SELECT arrival
            FROM ArrivalVO arrival
                LEFT JOIN arrival.ArrivalTable table
                LEFT JOIN arrival.Booking booking
                LEFT JOIN booking.Restaurant restaurant
                LEFT JOIN restaurant.Owner owner
            {where}
            ORDER BY booking.FromDateTimeUTC DESC
        ";

        return await RunHQLAsync<ArrivalVO>(query , parameterList , search);
    }
}
