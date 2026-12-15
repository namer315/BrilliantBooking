using Business;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Restaurant;
using Moq;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class DashboardSummaryTests
{
    [Fact]
    public async Task BuildBookingSummary_MixedStatuses_CalculatesConcreteMetricsAndSortsNextTwoHours()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var restaurant = new RestaurantVO { Id = Guid.Parse("10000000-0000-0000-0000-000000000001"), Name = "Venue A" };
        var activePending = CreateBooking(BookingVO.BookingStatus.Active, 2, false);
        var activeConfirmed = CreateBooking(BookingVO.BookingStatus.Active, 4, true);
        var checkedInOne = CreateBooking(BookingVO.BookingStatus.CheckedIn, 3, true);
        var checkedInTwo = CreateBooking(BookingVO.BookingStatus.CheckedIn, 5, true);
        var completedOne = CreateBooking(BookingVO.BookingStatus.Completed, 6, true);
        var completedTwo = CreateBooking(BookingVO.BookingStatus.Completed, 7, true);
        var completedThree = CreateBooking(BookingVO.BookingStatus.Completed, 8, true);
        var pastOne = CreateBooking(BookingVO.BookingStatus.Past, 2, true);
        var cancelledOne = CreateBooking(BookingVO.BookingStatus.Cancelled, 2, true);
        var cancelledTwo = CreateBooking(BookingVO.BookingStatus.Cancelled, 4, true);

        var bookings = new List<BookingVO>
        {
            activePending, activeConfirmed, checkedInOne, checkedInTwo,
            completedOne, completedTwo, completedThree, pastOne,
            cancelledOne, cancelledTwo
        };

        var later = CreateBooking(BookingVO.BookingStatus.Active, 2, true);
        later.FromTime = new TimeSpan(13, 30, 0);
        var sooner = CreateBooking(BookingVO.BookingStatus.Active, 3, true);
        sooner.FromTime = new TimeSpan(12, 30, 0);

        var bookingBe = new Mock<BookingBE>();
        BookingSH? capturedSearch = null;
        bookingBe
            .Setup(be => be.GetBookingBy(It.IsAny<BookingSH>()))
            .Callback<BookingSH>(search => capturedSearch = search)
            .ReturnsAsync(new List<BookingVO> { later, sooner });

        var sut = new DashboardBE(bookingBe.Object, new FixedUtcTimeProvider(fixedNow));
        var search = new BookingSH
        {
            Resturant = restaurant,
            TimeZoneInfo = TimeZoneInfo.Utc
        };

        var summary = await sut.BuildBookingSummary(bookings, search);

        Assert.Equal(10, summary.TotalBookings);
        Assert.Equal(2, summary.ActiveCount);
        Assert.Equal(2, summary.CheckedInCount);
        Assert.Equal(3, summary.CompletedCount);
        Assert.Equal(1, summary.PastCount);
        Assert.Equal(2, summary.CancelledCount);
        Assert.Equal(14, summary.ExpectedGuests);
        Assert.Equal(3.5, summary.AveragePartySize);
        Assert.Equal(20.0, summary.CancellationRate);
        Assert.Equal(new[] { sooner, later }, summary.NextTwoHours);
        Assert.Equal(new[] { activePending }, summary.PendingConfirmation);

        Assert.NotNull(capturedSearch);
        Assert.Same(restaurant, capturedSearch!.Resturant);
        Assert.Equal(fixedNow.UtcDateTime.AddHours(2), capturedSearch.BeforeDateTimeUTC);
        Assert.Contains(BookingVO.BookingStatus.Active, capturedSearch.BookingStatusList);
        bookingBe.Verify(be => be.GetBookingBy(It.IsAny<BookingSH>()), Times.Once);
    }

    [Fact]
    public async Task BuildBookingSummary_NoBookings_UsesZeroMetricsAndNoPendingConfirmation()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);
        var bookingBe = new Mock<BookingBE>();
        bookingBe
            .Setup(be => be.GetBookingBy(It.IsAny<BookingSH>()))
            .ReturnsAsync(new List<BookingVO>());
        var sut = new DashboardBE(bookingBe.Object, new FixedUtcTimeProvider(fixedNow));

        var summary = await sut.BuildBookingSummary(
            new List<BookingVO>(),
            new BookingSH { TimeZoneInfo = TimeZoneInfo.Utc });

        Assert.Equal(0, summary.TotalBookings);
        Assert.Equal(0, summary.ExpectedGuests);
        Assert.Equal(0, summary.AveragePartySize);
        Assert.Equal(0, summary.CancellationRate);
        Assert.Empty(summary.NextTwoHours);
        Assert.Empty(summary.PendingConfirmation);
    }

    private static BookingVO CreateBooking(
        BookingVO.BookingStatus status,
        int guestCount,
        bool confirmed)
        => new()
        {
            Id = Guid.NewGuid(),
            Status = status,
            GuestCount = guestCount,
            BookingConfirmed = confirmed,
            Date = new DateOnly(2026, 12, 14),
            FromTime = new TimeSpan(12, 0, 0),
            Customer = new CustomerVO { Name = "Guest" }
        };

    private sealed class FixedUtcTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedUtcTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
