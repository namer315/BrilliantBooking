using Data.VO.Booking;

namespace Data.DTO;

public class BookingDashboardSummaryDTO
{
    public int TotalBookings { get; init; }
    public int ActiveCount { get; init; }
    public int CheckedInCount { get; init; }
    public int CompletedCount { get; init; }
    public int PastCount { get; init; }
    public int CancelledCount { get; init; }

    public int ExpectedGuests { get; init; }
    public double AveragePartySize { get; init; }
    public double CancellationRate { get; init; }

    public IList<BookingVO> NextTwoHours { get; init; } = new List<BookingVO>();
    public IList<BookingVO> PendingConfirmation { get; init; } = new List<BookingVO>();
    public IList<BookingVO> LateBookings { get; init; } = new List<BookingVO>();
    public IList<BookingVO> ActionQueue { get; init; } = new List<BookingVO>();
}
