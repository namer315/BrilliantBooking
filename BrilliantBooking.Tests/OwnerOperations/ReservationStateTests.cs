using Business;
using Data.DAO;
using Data.Exceptions;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class ReservationStateTests
{
    [Fact]
    public async Task GetAvailableStartTimes_NoCapacityForParty_ReturnsNoTimes()
    {
        var restaurant = CreateRestaurant(DayOfWeek.Sunday);
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Small",
            GuestCount = 2,
            Capacity = 2,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { Restaurant = restaurant };
        floor.TableList.Add(table);
        var booking = CreateBooking(restaurant);
        booking.GuestCount = 5;
        var dao = new RecordingReservationDao();
        var sut = new BookingBE(dao);

        IList<TimeSpan> available = await sut.GetAvailableStartTimes(
            booking,
            new List<FloorVO> { floor },
            TimeSpan.FromHours(1));

        Assert.Empty(available);
    }

    [Fact]
    public async Task GetAvailableStartTimes_ClosedDay_ReturnsNoTimes()
    {
        var restaurant = CreateRestaurant(DayOfWeek.Sunday);
        restaurant.OpeningHourList[0].IsClosed = true;
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { Restaurant = restaurant };
        floor.TableList.Add(table);
        var booking = CreateBooking(restaurant);
        var sut = new BookingBE(new RecordingReservationDao());

        IList<TimeSpan> available = await sut.GetAvailableStartTimes(
            booking,
            new List<FloorVO> { floor },
            TimeSpan.FromHours(1));

        Assert.Empty(available);
    }

    [Fact]
    public async Task Persist_OverlappingActiveBooking_ThrowsConflictAndDoesNotMerge()
    {
        var restaurant = CreateRestaurant(DayOfWeek.Monday);
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Window 4",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var booking = CreateBooking(restaurant, table);
        var conflict = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = restaurant,
            BookingTable = table,
            Status = BookingVO.BookingStatus.Active,
            FromDateTimeUTC = booking.FromDateTimeUTC.AddMinutes(-30),
            ToDateTimeUTC = booking.FromDateTimeUTC.AddMinutes(30)
        };
        var dao = new RecordingReservationDao
        {
            ConflictBookings = new List<BookingVO> { conflict }
        };
        var sut = new RecordingReservationBe(dao);

        AppException exception = await Assert.ThrowsAsync<AppException>(
            () => sut.Persist(booking));

        Assert.Equal(ErrorCode.InvalidValue, exception.ErrorCode);
        Assert.Contains("active reservation already exists", exception.Message);
        Assert.False(booking.BookingConfirmed);
        Assert.Equal(0, dao.MergeCount);
    }

    [Fact]
    public async Task Persist_ValidNewReservation_SetsConfirmedCodeAndReturnsMergedBooking()
    {
        var restaurant = CreateRestaurant(DayOfWeek.Monday);
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Window 4",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var booking = CreateBooking(restaurant, table);
        var dao = new RecordingReservationDao();
        var sut = new RecordingReservationBe(dao);

        BookingVO persisted = await sut.Persist(booking);

        Assert.True(persisted.BookingConfirmed);
        Assert.Equal("#TBL-0042-CPT", persisted.ConfirmationCode);
        Assert.Equal(42L, persisted.Number);
        Assert.Equal(1, dao.MergeCount);
        Assert.Same(persisted, dao.MergedEntity);
    }

    [Fact]
    public async Task Persist_RepeatedInFlightSameWindow_ThrowsAlreadyBeingConfirmed()
    {
        var restaurant = CreateRestaurant(DayOfWeek.Monday);
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Window 4",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var booking = CreateBooking(restaurant, table);
        var dao = new RecordingReservationDao
        {
            BlockMerge = true
        };
        var sut = new RecordingReservationBe(dao);

        Task<BookingVO> first = sut.Persist(booking);
        await dao.MergeStarted.Task;

        AppException duplicate = await Assert.ThrowsAsync<AppException>(
            () => sut.Persist(booking));

        Assert.Equal(ErrorCode.InvalidValue, duplicate.ErrorCode);
        Assert.Contains("already being confirmed", duplicate.Message);
        Assert.Equal(1, dao.MergeCount);

        dao.ReleaseMerge.TrySetResult();
        await first;
    }

    private static RestaurantVO CreateRestaurant(DayOfWeek day)
    {
        var restaurant = new RestaurantVO
        {
            Id = Guid.NewGuid(),
            Name = "Venue A"
        };
        restaurant.OpeningHourList.Add(new RestaurantHourVO
        {
            Day = day,
            OpenTime = new TimeOnly(10, 0),
            CloseTime = new TimeOnly(22, 0),
            IsClosed = false
        });
        return restaurant;
    }

    private static BookingVO CreateBooking(RestaurantVO restaurant, TableVO? table = null)
    {
        var booking = new BookingVO
        {
            Id = Guid.Empty,
            Status = BookingVO.BookingStatus.Active,
            GuestCount = 4,
            Restaurant = restaurant,
            Customer = new CustomerVO { Id = Guid.NewGuid(), Name = "Guest" },
            BookingTable = table!,
            TimeZoneInfo = TimeZoneInfo.Utc
        };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2099, 1, 4, 18, 30, 0, DateTimeKind.Unspecified));
        return booking;
    }

    private sealed class RecordingReservationBe : BookingBE
    {
        public RecordingReservationBe(BookingDAO dao)
            : base(dao)
        {
        }

        protected override Task AssignNextUniqueCode(BookingVO booking)
        {
            booking.Code = "TBL-0042";
            return Task.CompletedTask;
        }

        protected override Task AssignNextUniqueNumber(BookingVO booking)
        {
            booking.Number = 42;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingReservationDao : BookingDAO
    {
        public IList<BookingVO> ConflictBookings { get; set; } = new List<BookingVO>();
        public BookingVO? MergedEntity { get; private set; }
        public int MergeCount { get; private set; }
        public bool BlockMerge { get; set; }
        public TaskCompletionSource MergeStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseMerge { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override Task<IList<BookingVO>> GetBookingBy(BookingSH search)
            => Task.FromResult(ConflictBookings);

        public override async Task<T> Merge<T>(T entity)
        {
            MergeCount++;
            MergedEntity = entity as BookingVO;
            if (BlockMerge)
            {
                MergeStarted.TrySetResult();
                await ReleaseMerge.Task;
            }
            return entity;
        }

        public override Task<int> Update<T>(
            T entity,
            string fieldName,
            object newValue,
            CancellationToken cancellationToken = default)
            => Task.FromResult(1);
    }
}
