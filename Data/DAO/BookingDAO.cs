using Data.DTO;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Restaurant;
using NHibernate;
using System.Collections;
using System.Collections.Generic;
using static Data.VO.MenuVO;

namespace Data.DAO;

public class BookingDAO : NHibernateRepository
{
    public virtual async Task<BookingVO> GetBookingBy(Guid id)
    {
        IQuery query = Session.CreateQuery(@"
            SELECT booking
            FROM BookingVO booking
                LEFT JOIN booking.Restaurant restaurant
                LEFT JOIN booking.BookingTable bookingTable
                LEFT JOIN booking.Customer customer
            WHERE booking.Id = :id
        ")
            .SetParameter("id" , id)
            .SetMaxResults(1);

        BookingVO booking = await query.UniqueResultAsync<BookingVO>();

        if (booking?.Restaurant is not null)
        {
            await new RestaurantDAO().InitializeForBookingAsync(booking.Restaurant);
        }

        return booking;
    }

    public virtual async Task<IList<BookingVO>> GetBookingBy(BookingSH search)
    {
        string order = string.Empty;
        IList<string> conditions = new List<string>();
        IList<(string , object)> parameters = new List<(string , object)>();

        if (search.Customer != null)
        {
            conditions.Add("customer.Id = :customerId");
            parameters.Add(("customerId" , search.Customer.Id));
        }

        if (search.Date.HasValue)
        {
            conditions.Add("booking.Date = :date");
            parameters.Add(("date" , search.Date.Value));
        }

        /*if (search.FromTime.HasValue && search.ToTime.HasValue)
        {
            //booking.FromTime BETWEEN :fromTime AND :fromTime
            //OR booking.ToTime BETWEEN: toTime AND :toTime
            conditions.Add(@"(
                booking.FromTime < :toTime
                AND booking.FromTime > :fromTime
                )");
            //AND booking.ToTime > :fromTime
            parameters.Add(("fromTime" , search.FromTime.Value));
            parameters.Add(("toTime" , search.ToTime.Value));
        }
        if (search.FromTime.HasValue)
        {
            conditions.Add("booking.FromTime >= :fromTime");
            parameters.Add(("fromTime" , search.FromTime.Value));
        }

        if (search.ToTime.HasValue)
        {
            conditions.Add("booking.ToTime <= :toTime");
            parameters.Add(("toTime" , search.ToTime.Value));
        }*/

        if (!string.IsNullOrEmpty(search.Text))
        {
            conditions.Add("(lower(booking.Reference) like :text "
                + "OR lower(booking.Occasion) like :text "
                + "OR lower(booking.Note) like :text "
                + "OR lower(booking.ConfirmationCode) like :text "
                + "OR lower(customer.Name) like :text "
                + "OR lower(customer.Phone) like :text "
                + "OR lower(customer.Email) like :text "
                + "OR lower(restaurant.Name) like :text "
                + "OR EXISTS (SELECT 1 FROM RestaurantCuisineVO restaurantCuisine WHERE restaurantCuisine.Restaurant = restaurant AND lower(restaurantCuisine.Cuisine.Name) like :text) "
                + "OR lower(restaurant.Location) like :text "
                + "OR lower(restaurant.Address) like :text "
                + "OR lower(bookingTable.Name) like :text "
                + "OR lower(bookingTable.Zone) like :text)");
            parameters.Add(("text" , $"%{search.Text.Trim().ToLowerInvariant()}%"));
        }

        /*if (search.FromDateTimeUTC.HasValue)
        {
            conditions.Add("booking.FromDateTimeUTC >= :fromDate");
            parameters.Add(("fromDate" , search.FromDateTimeUTC.Value));
        }

        if (search.ToDateTimeUTC.HasValue)
        {
            conditions.Add("booking.ToDateTimeUTC <= :toDate");
            parameters.Add(("toDate" , search.ToDateTimeUTC.Value));
        }*/
        if (search.FromDateTimeUTC.HasValue && search.ToDateTimeUTC.HasValue)
        {
            conditions.Add("booking.FromDateTimeUTC < :toDate AND booking.ToDateTimeUTC > :fromDate");
            parameters.Add(("fromDate" , search.FromDateTimeUTC.Value));
            parameters.Add(("toDate" , search.ToDateTimeUTC.Value));
        }
        else if (search.FromDateTimeUTC.HasValue)
        {
            conditions.Add("booking.FromDateTimeUTC >= :fromDate");
            parameters.Add(("fromDate" , search.FromDateTimeUTC.Value));
        }
        else if (search.ToDateTimeUTC.HasValue)
        {
            conditions.Add("booking.ToDateTimeUTC <= :toDate");
            parameters.Add(("toDate" , search.ToDateTimeUTC.Value));
        }
        else if (search.BeforeDateTimeUTC.HasValue)
        {
            conditions.Add("booking.FromDateTimeUTC <= :beforeDate");
            parameters.Add(("beforeDate" , search.BeforeDateTimeUTC.Value));
        }

        if (search.Resturant is not null)
        {

            conditions.Add("restaurant.Id = :restaurantId");
            parameters.Add(("restaurantId" , search.Resturant.Id));
        }

        if (search.BookingStatusList is { Count: > 0 })
        {
            conditions.Add("booking.Status in (:bookingStatuses)");
            parameters.Add(("bookingStatuses" , search.BookingStatusList));
        }

        if(search.IgnoreBooking is not null)
        {

            conditions.Add("booking.Id <> :ignoreBookingId");
            parameters.Add(("ignoreBookingId" , search.IgnoreBooking.Id));
        }

        switch (search.Route)
        {
            case NavigationRoutes.Dashboard:
                //order = "ORDER BY booking.Date , booking.FromTime";
                break;
            case NavigationRoutes.Booking:
                //order = "ORDER BY booking.Date DESC , booking.FromTime";
                break;
            default:
                order = "ORDER BY booking.FromDateTimeUTC DESC , hour(booking.FromDateTimeUTC) , minute(booking.FromDateTimeUTC)";//, booking.FromTime
                break;
        }

        string where = conditions.Count > 0
            ? "WHERE " + string.Join(" AND " , conditions)
            : string.Empty;

        string query = $@"
            SELECT booking
            FROM BookingVO booking
                LEFT JOIN booking.Restaurant restaurant
                LEFT JOIN booking.BookingTable bookingTable
                LEFT JOIN booking.Customer customer
            {where}
            {order}
        ";

        return await RunHQLAsync<BookingVO>(query , parameters , search);
    }

    public virtual async Task<IList<BookingAvailabilityDTO>> GetBookingAvailabilityBy(
        IReadOnlyList<Guid> restaurantIds,
        DateTime fromUtc,
        DateTime toUtc,
        IList<BookingVO.BookingStatus> statuses)
    {
        if (restaurantIds is not { Count: > 0 })
        {
            return Array.Empty<BookingAvailabilityDTO>();
        }

        Guid[] ids = restaurantIds.Distinct().ToArray();
        IQuery query = Session.CreateQuery(@"
            SELECT restaurant.Id,
                   bookingTable.Id,
                   booking.FromDateTimeUTC,
                   booking.ToDateTimeUTC
            FROM BookingVO booking
                LEFT JOIN booking.Restaurant restaurant
                LEFT JOIN booking.BookingTable bookingTable
            WHERE restaurant.Id in (:restaurantIds)
              AND booking.FromDateTimeUTC < :toUtc
              AND booking.ToDateTimeUTC > :fromUtc
              AND booking.Status in (:statuses)
        ")
            .SetParameterList("restaurantIds", ids)
            .SetParameter("fromUtc", fromUtc)
            .SetParameter("toUtc", toUtc)
            .SetParameterList("statuses", statuses);

        IList rows = await query.ListAsync();
        var result = new List<BookingAvailabilityDTO>(rows.Count);
        foreach (object[] row in rows)
        {
            result.Add(new BookingAvailabilityDTO
            {
                RestaurantId = (Guid)row[0],
                TableId = row[1] is Guid tableId ? tableId : null,
                FromDateTimeUTC = (DateTime)row[2],
                ToDateTimeUTC = (DateTime)row[3]
            });
        }

        return result;
    }
}
