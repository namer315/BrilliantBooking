using Business;
using Data.DAO;
using Data.Exceptions;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class LateBookingCheckInTests
{
    [Fact]
    public async Task CheckIn_ActiveBookingFifteenMinutesLate_PersistsArrivalWithoutChangingWindow()
    {
        var booking = CreateBooking();
        var dao = new RecordingDao(booking);
        var sut = new BookingService(dao);
        var from = booking.FromDateTimeUTC;
        var to = booking.ToDateTimeUTC;

        await sut.ChangeBookingStatus(new BookingVO { Id = booking.Id }, BookingVO.BookingStatus.CheckedIn);

        Assert.Same(booking, Assert.Single(dao.MergedBookings));
        Assert.Equal(BookingVO.BookingStatus.CheckedIn, booking.Status);
        Assert.NotNull(booking.Arrival);
        Assert.Same(booking, booking.Arrival.Booking);
        Assert.Same(booking.BookingTable, booking.Arrival.ArrivalTable);
        Assert.Equal(ArrivalVO.ArrivalStatus.Arrived, booking.Arrival.Status);
        Assert.Equal(booking.GuestCount, booking.Arrival.PartySize);
        Assert.Equal(TableVO.TableStatus.Seated, booking.BookingTable.Status);
        Assert.Equal(from, booking.FromDateTimeUTC);
        Assert.Equal(to, booking.ToDateTimeUTC);
        Assert.Same(booking, dao.OverlapSearch!.IgnoreBooking);
    }

    [Theory]
    [InlineData(true, BookingVO.BookingStatus.Active)]
    [InlineData(true, BookingVO.BookingStatus.CheckedIn)]
    [InlineData(false, BookingVO.BookingStatus.Active)]
    [InlineData(false, BookingVO.BookingStatus.CheckedIn)]
    public async Task Persist_PastCreationOrEdit_RejectsEvenWithSuppliedCheckedInStatus(
        bool isNew, BookingVO.BookingStatus status)
    {
        var booking = CreateBooking();
        if (isNew)
            booking.Id = Guid.Empty;
        booking.Status = status;
        var dao = new RecordingDao(booking);

        var error = await Assert.ThrowsAsync<AppException>(() => new BookingService(dao).Persist(booking));

        Assert.Equal(ErrorCode.InvalidValue, error.ErrorCode);
        Assert.Contains("From Time", error.Message);
        Assert.Empty(dao.MergedBookings);
    }

    [Theory]
    [InlineData("customer", ErrorCode.FieldIsRequired, "Name")]
    [InlineData("guest", ErrorCode.FieldIsRequired, "GuestCount")]
    [InlineData("table", ErrorCode.FieldIsRequired, "BookingTable")]
    [InlineData("capacity", ErrorCode.InvalidValue, "GuestCount")]
    [InlineData("closed", ErrorCode.InvalidValue, "the restaurant is closed on this date")]
    [InlineData("hours", ErrorCode.InvalidValue, "the dining window must be within")]
    [InlineData("midnight", ErrorCode.InvalidValue, "cross-midnight reservations are not accepted")]
    [InlineData("endBeforeStart", ErrorCode.InvalidValue, "ToDateTimeUTC")]
    [InlineData("zeroDuration", ErrorCode.InvalidValue, "the end time must be after the start time")]
    [InlineData("overlap", ErrorCode.InvalidValue, "an active reservation already exists")]
    public async Task CheckIn_LateBooking_KeepsOtherValidations(
        string invalidField, ErrorCode expected, string expectedMessage)
    {
        var booking = CreateBooking();
        var dao = new RecordingDao(booking);
        switch (invalidField)
        {
            case "customer": booking.Customer.Name = ""; break;
            case "guest": booking.GuestCount = 0; break;
            case "table": booking.BookingTable = null!; break;
            case "capacity": booking.GuestCount = 5; break;
            case "closed":
                booking.Restaurant.OpeningHourList.Add(new RestaurantHourVO
                {
                    Day = booking.FromDateTimeUTC.DayOfWeek, IsClosed = true
                });
                break;
            case "hours":
                booking.FromDateTimeUTC = booking.FromDateTimeUTC.Date.AddDays(-1).AddHours(12);
                booking.ToDateTimeUTC = booking.FromDateTimeUTC.AddHours(1);
                booking.Restaurant.OpeningHourList.Add(new RestaurantHourVO
                {
                    Day = booking.FromDateTimeUTC.DayOfWeek,
                    CloseTime = new TimeOnly(12, 30)
                });
                break;
            case "midnight":
                booking.ToDateTimeUTC = booking.FromDateTimeUTC.Date.AddDays(1).AddHours(1);
                booking.Restaurant.OpeningHourList.Add(new RestaurantHourVO
                {
                    Day = booking.FromDateTimeUTC.DayOfWeek
                });
                break;
            case "endBeforeStart": booking.ToDateTimeUTC = booking.FromDateTimeUTC.AddMinutes(-1); break;
            case "zeroDuration": booking.ToDateTimeUTC = booking.FromDateTimeUTC; break;
            case "overlap":
                dao.Conflicts.Add(new BookingVO { BookingTable = booking.BookingTable });
                break;
        }

        var error = await Assert.ThrowsAsync<AppException>(() =>
            new BookingService(dao).ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn));

        Assert.Equal(expected, error.ErrorCode);
        Assert.Contains(expectedMessage, error.Message);
        Assert.Empty(dao.MergedBookings);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CheckIn_ScopeEndsAfterSuccessOrFailure_OrdinaryPersistStillRejectsPastStart(bool fail)
    {
        var booking = CreateBooking();
        var dao = new RecordingDao(booking) { FailMerge = fail };
        var sut = new BookingService(dao);
        if (fail)
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn));
        else
            await sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn);
        dao.MergedBookings.Clear();
        dao.FailMerge = false;

        var error = await Assert.ThrowsAsync<AppException>(() => sut.Persist(booking));

        Assert.Equal(ErrorCode.InvalidValue, error.ErrorCode);
        Assert.Contains("From Time", error.Message);
        Assert.Empty(dao.MergedBookings);
        await Assert.ThrowsAsync<AppException>(() => sut.ValidateTap(1, booking));
    }

    [Fact]
    public async Task CheckIn_ConcurrentOrdinaryPersist_DoesNotInheritLateStartPermission()
    {
        var booking = CreateBooking();
        var dao = new RecordingDao(booking)
        {
            SearchStarted = new(TaskCreationOptions.RunContinuationsAsynchronously),
            ContinueSearch = new(TaskCreationOptions.RunContinuationsAsynchronously)
        };
        var sut = new BookingService(dao);
        Task checkIn = sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn);
        try
        {
            await dao.SearchStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var other = CreateBooking();
            other.BookingTable.Id = Guid.NewGuid();

            var error = await Assert.ThrowsAsync<AppException>(() => sut.Persist(other));

            Assert.Equal(ErrorCode.InvalidValue, error.ErrorCode);
            Assert.Contains("From Time", error.Message);
            Assert.Empty(dao.MergedBookings);
        }
        finally
        {
            dao.ContinueSearch.TrySetResult();
            await checkIn;
        }
        Assert.Same(booking, Assert.Single(dao.MergedBookings));
    }

    private static BookingVO CreateBooking()
    {
        var start = DateTime.UtcNow.AddMinutes(-15);
        return new BookingVO
        {
            Id = Guid.NewGuid(),
            Status = BookingVO.BookingStatus.Active,
            Customer = new CustomerVO { Id = Guid.NewGuid(), Name = "Guest" },
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            BookingTable = new TableVO { Id = Guid.NewGuid(), Capacity = 4 },
            GuestCount = 2,
            FromDateTimeUTC = start,
            ToDateTimeUTC = start.AddHours(1),
            TimeZoneInfo = TimeZoneInfo.Utc
        };
    }

    private sealed class BookingService(BookingDAO dao) : BookingBE(dao)
    {
        protected override Task AssignNextUniqueCode(BookingVO booking) => Task.CompletedTask;
        protected override Task AssignNextUniqueNumber(BookingVO booking) => Task.CompletedTask;
    }

    private sealed class RecordingDao(BookingVO booking) : BookingDAO
    {
        public List<BookingVO> MergedBookings { get; } = [];
        public List<BookingVO> Conflicts { get; } = [];
        public BookingSH? OverlapSearch { get; private set; }
        public bool FailMerge { get; set; }
        public TaskCompletionSource? SearchStarted { get; init; }
        public TaskCompletionSource? ContinueSearch { get; init; }

        public override Task<BookingVO> GetBookingBy(Guid id) => Task.FromResult(booking);

        public override async Task<IList<BookingVO>> GetBookingBy(BookingSH search)
        {
            OverlapSearch = search;
            SearchStarted?.TrySetResult();
            if (ContinueSearch is not null)
                await ContinueSearch.Task;
            return Conflicts;
        }

        public override Task<T> Merge<T>(T entity)
        {
            if (FailMerge)
                throw new InvalidOperationException("Persistence failed");
            MergedBookings.Add(Assert.IsType<BookingVO>(entity));
            return Task.FromResult(entity);
        }
    }
}
