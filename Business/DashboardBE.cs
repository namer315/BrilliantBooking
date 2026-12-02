using Data.DTO;
using Data.VO.Booking;
using Data.VO.Restaurant;

namespace Business;

public class DashboardBE
{
    public Task<IList<RestaurantVO>> GetOperationsVenuesAsync()
        => Task.FromResult<IList<RestaurantVO>>(new List<RestaurantVO>());

    public BookingDashboardSummaryDTO BuildBookingSummary(IEnumerable<BookingVO> bookings, DateTime now)
    {
        var list = bookings.ToList();
        var today = DateOnly.FromDateTime(now);
        var nowTime = now.TimeOfDay;
        var windowEnd = nowTime.Add(TimeSpan.FromHours(2));

        var open = list
            .Where(b => b.Status is BookingVO.BookingStatus.Active or BookingVO.BookingStatus.CheckedIn)
            .ToList();
        var cancelled = list.Count(b => b.Status == BookingVO.BookingStatus.Cancelled);

        return new BookingDashboardSummaryDTO
        {
            TotalBookings = list.Count,
            ActiveCount = list.Count(b => b.Status == BookingVO.BookingStatus.Active),
            CheckedInCount = list.Count(b => b.Status == BookingVO.BookingStatus.CheckedIn),
            CompletedCount = list.Count(b => b.Status == BookingVO.BookingStatus.Completed),
            PastCount = list.Count(b => b.Status == BookingVO.BookingStatus.Past),
            CancelledCount = cancelled,

            ExpectedGuests = open.Sum(b => b.GuestCount),
            AveragePartySize = open.Count == 0 ? 0 : Math.Round(open.Average(b => b.GuestCount), 1),
            CancellationRate = list.Count == 0 ? 0 : Math.Round(cancelled * 100.0 / list.Count, 1),

            NextTwoHours = open
                .Where(b => b.Date == today && b.FromTime >= nowTime && b.FromTime <= windowEnd)
                .OrderBy(b => b.FromTime)
                .ToList(),

            PendingConfirmation = list
                .Where(b => b.Status == BookingVO.BookingStatus.Active && !b.BookingConfirmed)
                .OrderBy(b => b.Date).ThenBy(b => b.FromTime)
                .ToList()
        };
    }
}
