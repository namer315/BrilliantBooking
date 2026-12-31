using Data.DTO;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace Business;

public class DashboardBE
{
    private readonly BookingBE _bookingBE;
    private readonly TimeProvider _timeProvider;

    public DashboardBE()
        : this(new BookingBE() , TimeProvider.System)
    {
    }

    public DashboardBE(BookingBE bookingBE , TimeProvider? timeProvider = null)
    {
        _bookingBE = bookingBE ?? throw new ArgumentNullException(nameof(bookingBE));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public virtual async Task<IList<RestaurantVO>> GetOperationsVenuesAsync()
        => await new RestaurantBE().GetResturantList();

    public static bool IsLate(BookingVO booking, DateTime utcNow)
        => booking.Status == BookingVO.BookingStatus.Active
            && booking.FromDateTimeUTC != default
            && booking.FromDateTimeUTC <= utcNow.AddMinutes(-15);

    public void ApplyFloorStatuses(
        IEnumerable<TableVO> tables,
        IEnumerable<BookingVO> bookings,
        IEnumerable<ArrivalVO> arrivals,
        DateTime utcNow)
    {
        var reservedTableIds = bookings
            .Where(booking => booking.Status == BookingVO.BookingStatus.Active
                && booking.BookingTable is not null
                && booking.FromDateTimeUTC <= utcNow && utcNow < booking.ToDateTimeUTC)
            .Select(booking => booking.BookingTable.Id)
            .Concat(arrivals
                .Where(arrival => arrival.Status == ArrivalVO.ArrivalStatus.Arrived
                    && arrival.ArrivalTable is not null)
                .Select(arrival => arrival.ArrivalTable.Id))
            .ToHashSet();

        foreach (var table in tables)
        {
            table.Status = table.Arrival is not null
                ? TableVO.TableStatus.Seated
                : reservedTableIds.Contains(table.Id)
                    ? TableVO.TableStatus.Reserved
                    : TableVO.TableStatus.Available;
        }
    }

    public virtual async Task<IList<TableVO>> GetTableListBy(RestaurantVO? restaurant)
    {
        if (restaurant is null)
            return new List<TableVO>();

        IList<FloorVO> floors = await new FloorBE().GetFloorListBy(restaurant);
        return floors
            .SelectMany(floor => floor.TableList)
            .ToList();
    }

    public async Task<BookingDashboardSummaryDTO> BuildBookingSummary(IList<BookingVO> bookingList , BookingSH search)
    {
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        DateTime nowPlusTwoHours = now.AddHours(2);
        DateOnly today = DateOnly.FromDateTime(now);
        TimeSpan nowTime = now.TimeOfDay;
        TimeSpan windowEnd = nowTime.Add(TimeSpan.FromHours(2));

        IList<BookingVO> openList = bookingList
            .Where(b => b.Status is BookingVO.BookingStatus.Active or BookingVO.BookingStatus.CheckedIn)
            .ToList();
        var cancelledList = bookingList.Count(b => b.Status == BookingVO.BookingStatus.Cancelled);

        IList<BookingVO> Next2Hours = (await _bookingBE.GetBookingBy(new BookingSH
        {
            Resturant = search.Resturant ,
            FromDateTimeUTC = now ,
            ToDateTimeUTC = nowPlusTwoHours ,
            TimeZoneInfo = search.TimeZoneInfo ,
            PageSize = int.MaxValue,
            BookingStatusList = new List<BookingVO.BookingStatus>() {
                BookingVO.BookingStatus.Active
            }
        }))
            .Where(b => b.Status == BookingVO.BookingStatus.Active
                && b.FromDateTimeUTC >= now
                && b.FromDateTimeUTC <= nowPlusTwoHours)
            .OrderBy(b => b.FromDateTimeUTC)
            .ToList();

        IList<BookingVO> actionQueue = bookingList
            .Where(b => b.Status is BookingVO.BookingStatus.Active or BookingVO.BookingStatus.CheckedIn)
            .OrderByDescending(b => b.Status == BookingVO.BookingStatus.CheckedIn)
            .ThenBy(b => b.FromDateTimeUTC)
            .Take(5)
            .ToList();

        return new BookingDashboardSummaryDTO
        {
            TotalBookings = bookingList.Count ,
            ActiveCount = bookingList.Count(b => b.Status == BookingVO.BookingStatus.Active) ,
            CheckedInCount = bookingList.Count(b => b.Status == BookingVO.BookingStatus.CheckedIn) ,
            CompletedCount = bookingList.Count(b => b.Status == BookingVO.BookingStatus.Completed) ,
            PastCount = bookingList.Count(b => b.Status == BookingVO.BookingStatus.Past) ,
            CancelledCount = cancelledList ,

            ExpectedGuests = openList.Sum(b => b.GuestCount) ,
            AveragePartySize = openList.Count == 0 ? 0 : Math.Round(openList.Average(b => b.GuestCount) , 1) ,
            CancellationRate = bookingList.Count == 0 ? 0 : Math.Round(cancelledList * 100.0 / bookingList.Count , 1) ,

            //NextTwoHours = openList
            //    .Where(b => b.Date == today && b.FromTime >= nowTime && b.FromTime <= windowEnd)
            //    .OrderBy(b => b.FromTime)
            //    .ToList() ,
            NextTwoHours = Next2Hours ,

            PendingConfirmation = bookingList
                .Where(b => b.Status == BookingVO.BookingStatus.Active && !b.BookingConfirmed)
                .OrderBy(b => b.Date).ThenBy(b => b.FromTime)
                .ToList() ,

            LateBookings = bookingList
                .Where(b => IsLate(b, now))
                .OrderBy(b => b.FromDateTimeUTC)
                .ToList(),

            ActionQueue = actionQueue
        };
    }
}
