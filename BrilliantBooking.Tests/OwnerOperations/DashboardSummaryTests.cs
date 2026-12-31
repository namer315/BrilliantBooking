using Business;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;
using Moq;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class DashboardSummaryTests
{
    [Fact]
    public void IsLate_ActiveBookingAtFifteenMinuteThreshold_ReturnsTrue()
    {
        var utcNow = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        var booking = new BookingVO
        {
            Status = BookingVO.BookingStatus.Active,
            FromDateTimeUTC = utcNow.AddMinutes(-15)
        };

        Assert.True(DashboardBE.IsLate(booking, utcNow));
    }

    [Fact]
    public void IsLate_ActiveBookingOneTickBeforeThreshold_ReturnsFalse()
    {
        var utcNow = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        var booking = new BookingVO
        {
            Status = BookingVO.BookingStatus.Active,
            FromDateTimeUTC = utcNow.AddMinutes(-15).AddTicks(1)
        };

        Assert.False(DashboardBE.IsLate(booking, utcNow));
    }

    [Theory]
    [InlineData(BookingVO.BookingStatus.CheckedIn)]
    [InlineData(BookingVO.BookingStatus.Completed)]
    [InlineData(BookingVO.BookingStatus.Past)]
    [InlineData(BookingVO.BookingStatus.Cancelled)]
    public void IsLate_NonActiveBookingPastThreshold_ReturnsFalse(BookingVO.BookingStatus status)
    {
        var utcNow = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        var booking = new BookingVO
        {
            Status = status,
            FromDateTimeUTC = utcNow.AddMinutes(-30)
        };

        Assert.False(DashboardBE.IsLate(booking, utcNow));
    }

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
        later.FromDateTimeUTC = fixedNow.UtcDateTime.AddMinutes(90);
        var sooner = CreateBooking(BookingVO.BookingStatus.Active, 3, true);
        sooner.FromTime = new TimeSpan(12, 30, 0);
        sooner.FromDateTimeUTC = fixedNow.UtcDateTime.AddMinutes(30);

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
        Assert.Equal(
            new[] { checkedInOne, checkedInTwo, activePending, activeConfirmed },
            summary.ActionQueue);

        Assert.NotNull(capturedSearch);
        Assert.Same(restaurant, capturedSearch!.Resturant);
        Assert.Equal(fixedNow.UtcDateTime, capturedSearch.FromDateTimeUTC);
        Assert.Equal(fixedNow.UtcDateTime.AddHours(2), capturedSearch.ToDateTimeUTC);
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

    [Fact]
    public async Task BuildBookingSummary_NextTwoHoursUtcBoundaries_IncludesOnlyAtStartAndEndActive()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var start = CreateBooking(BookingVO.BookingStatus.Active, 2, true);
        start.FromTime = new TimeSpan(12, 0, 0);
        start.FromDateTimeUTC = fixedNow.UtcDateTime;
        var end = CreateBooking(BookingVO.BookingStatus.Active, 4, true);
        end.FromTime = new TimeSpan(14, 0, 0);
        end.FromDateTimeUTC = fixedNow.UtcDateTime.AddHours(2);
        var before = CreateBooking(BookingVO.BookingStatus.Active, 3, true);
        before.FromTime = new TimeSpan(11, 59, 59);
        before.FromDateTimeUTC = fixedNow.UtcDateTime.AddTicks(-1);
        var after = CreateBooking(BookingVO.BookingStatus.Active, 5, true);
        after.FromTime = new TimeSpan(14, 0, 1);
        after.FromDateTimeUTC = fixedNow.UtcDateTime.AddHours(2).AddTicks(1);
        var cancelledInside = CreateBooking(BookingVO.BookingStatus.Cancelled, 6, true);
        cancelledInside.FromTime = new TimeSpan(13, 0, 0);
        cancelledInside.FromDateTimeUTC = fixedNow.UtcDateTime.AddHours(1);

        var bookingBe = new Mock<BookingBE>();
        BookingSH? capturedSearch = null;
        bookingBe
            .Setup(be => be.GetBookingBy(It.IsAny<BookingSH>()))
            .Callback<BookingSH>(search => capturedSearch = search)
            .ReturnsAsync(new List<BookingVO>
            {
                after,
                cancelledInside,
                before,
                end,
                start
            });

        var sut = new DashboardBE(bookingBe.Object, new FixedUtcTimeProvider(fixedNow));

        var summary = await sut.BuildBookingSummary(
            new List<BookingVO>
            {
                before,
                start,
                cancelledInside,
                end,
                after
            },
            new BookingSH
            {
                Resturant = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" },
                TimeZoneInfo = TimeZoneInfo.Utc
            });

        Assert.Equal(new[] { start, end }, summary.NextTwoHours);
        Assert.NotNull(capturedSearch);
        Assert.Equal(fixedNow.UtcDateTime, capturedSearch!.FromDateTimeUTC);
        Assert.Equal(fixedNow.UtcDateTime.AddHours(2), capturedSearch.ToDateTimeUTC);
        Assert.Equal(TimeZoneInfo.Utc, capturedSearch.TimeZoneInfo);
        Assert.Equal(
            new[] { BookingVO.BookingStatus.Active },
            capturedSearch.BookingStatusList);
    }

    [Fact]
    public async Task BuildBookingSummary_ActionQueue_PrioritizesCheckedInAndLimitsToFiveOperationalBookings()
    {
        var fixedNow = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var checkedInSoon = CreateBooking(BookingVO.BookingStatus.CheckedIn, 2, true);
        checkedInSoon.FromTime = new TimeSpan(11, 0, 0);
        checkedInSoon.FromDateTimeUTC = fixedNow.UtcDateTime.AddHours(-1);
        var checkedInLater = CreateBooking(BookingVO.BookingStatus.CheckedIn, 3, true);
        checkedInLater.FromTime = new TimeSpan(11, 30, 0);
        checkedInLater.FromDateTimeUTC = fixedNow.UtcDateTime.AddMinutes(-30);
        var activeSoon = CreateBooking(BookingVO.BookingStatus.Active, 4, true);
        activeSoon.FromTime = new TimeSpan(12, 0, 0);
        activeSoon.FromDateTimeUTC = fixedNow.UtcDateTime;
        var activeLater = CreateBooking(BookingVO.BookingStatus.Active, 5, true);
        activeLater.FromTime = new TimeSpan(12, 30, 0);
        activeLater.FromDateTimeUTC = fixedNow.UtcDateTime.AddMinutes(30);
        var activeLastIncluded = CreateBooking(BookingVO.BookingStatus.Active, 6, true);
        activeLastIncluded.FromTime = new TimeSpan(13, 0, 0);
        activeLastIncluded.FromDateTimeUTC = fixedNow.UtcDateTime.AddHours(1);
        var activeExcluded = CreateBooking(BookingVO.BookingStatus.Active, 7, true);
        activeExcluded.FromTime = new TimeSpan(13, 30, 0);
        activeExcluded.FromDateTimeUTC = fixedNow.UtcDateTime.AddMinutes(90);
        var completed = CreateBooking(BookingVO.BookingStatus.Completed, 8, true);
        var cancelled = CreateBooking(BookingVO.BookingStatus.Cancelled, 9, true);

        var bookingBe = new Mock<BookingBE>();
        bookingBe
            .Setup(be => be.GetBookingBy(It.IsAny<BookingSH>()))
            .ReturnsAsync(new List<BookingVO>());

        var sut = new DashboardBE(bookingBe.Object, new FixedUtcTimeProvider(fixedNow));

        var summary = await sut.BuildBookingSummary(
            new List<BookingVO>
            {
                activeExcluded,
                completed,
                activeLater,
                checkedInLater,
                activeSoon,
                cancelled,
                activeLastIncluded,
                checkedInSoon
            },
            new BookingSH { TimeZoneInfo = TimeZoneInfo.Utc });

        Assert.Equal(
            new[]
            {
                checkedInSoon,
                checkedInLater,
                activeSoon,
                activeLater,
                activeLastIncluded
            },
            summary.ActionQueue);
        Assert.DoesNotContain(completed, summary.ActionQueue);
        Assert.DoesNotContain(cancelled, summary.ActionQueue);
        Assert.DoesNotContain(activeExcluded, summary.ActionQueue);
    }

    [Fact]
    public async Task BuildBookingSummary_LateBookings_OnlyIncludesOverdueExpectedGuestsInArrivalOrder()
    {
        var now = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var oldest = CreateBooking(BookingVO.BookingStatus.Active, 2, true);
        oldest.FromDateTimeUTC = now.UtcDateTime.AddMinutes(-30);
        var atThreshold = CreateBooking(BookingVO.BookingStatus.Active, 3, true);
        atThreshold.FromDateTimeUTC = now.UtcDateTime.AddMinutes(-15);
        var notLate = CreateBooking(BookingVO.BookingStatus.Active, 2, true);
        notLate.FromDateTimeUTC = now.UtcDateTime.AddMinutes(-14);
        var checkedIn = CreateBooking(BookingVO.BookingStatus.CheckedIn, 2, true);
        checkedIn.FromDateTimeUTC = now.UtcDateTime.AddHours(-1);
        var bookingBe = new Mock<BookingBE>();
        bookingBe.Setup(be => be.GetBookingBy(It.IsAny<BookingSH>()))
            .ReturnsAsync(new List<BookingVO>());
        var sut = new DashboardBE(bookingBe.Object, new FixedUtcTimeProvider(now));

        var summary = await sut.BuildBookingSummary(
            new List<BookingVO> { atThreshold, checkedIn, notLate, oldest },
            new BookingSH { TimeZoneInfo = TimeZoneInfo.Utc });

        Assert.Equal(new[] { oldest, atThreshold }, summary.LateBookings);
    }

    [Fact]
    public void ApplyFloorStatuses_ReservesArrivedAndActiveTablesAndKeepsSeatedTablesOccupied()
    {
        var now = new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
        var arrivedTable = new TableVO { Id = Guid.NewGuid() };
        var reservedTable = new TableVO { Id = Guid.NewGuid() };
        var seatedTable = new TableVO { Id = Guid.NewGuid(), Arrival = new ArrivalVO() };
        var freeTable = new TableVO { Id = Guid.NewGuid(), Status = TableVO.TableStatus.Reserved };
        var arrival = new ArrivalVO { Status = ArrivalVO.ArrivalStatus.Arrived, ArrivalTable = arrivedTable };
        var booking = new BookingVO
        {
            BookingTable = reservedTable,
            Status = BookingVO.BookingStatus.Active,
            FromDateTimeUTC = now.AddMinutes(-15),
            ToDateTimeUTC = now.AddMinutes(15)
        };
        var sut = new DashboardBE();

        sut.ApplyFloorStatuses(new[] { arrivedTable, reservedTable, seatedTable, freeTable },
            new[] { booking }, new[] { arrival }, now);

        Assert.Equal(TableVO.TableStatus.Reserved, arrivedTable.Status);
        Assert.Equal(TableVO.TableStatus.Reserved, reservedTable.Status);
        Assert.Equal(TableVO.TableStatus.Seated, seatedTable.Status);
        Assert.Equal(TableVO.TableStatus.Available, freeTable.Status);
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
