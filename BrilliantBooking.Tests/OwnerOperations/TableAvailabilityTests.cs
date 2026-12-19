using Business;
using Data.DAO;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class TableAvailabilityTests
{
    [Fact]
    public async Task CheckAvilableTables_OverlappingBooking_ReservesMatchingTableAndKeepsOtherTableAvailable()
    {
        var overlappingTable = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Available };
        var otherTable = new TableVO { Id = Guid.NewGuid(), Name = "T2", Status = TableVO.TableStatus.Seated };
        var floor = new FloorVO
        {
            TableList = new List<TableVO> { overlappingTable, otherTable }
        };
        var existingBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            BookingTable = overlappingTable,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var requestedBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { existingBooking }
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Equal(TableVO.TableStatus.Reserved, overlappingTable.Status);
        Assert.Equal(TableVO.TableStatus.Available, otherTable.Status);
        Assert.Equal(0, dao.MergeCount);
        Assert.NotNull(dao.CapturedSearch);
        Assert.Same(requestedBooking.Restaurant, dao.CapturedSearch!.Resturant);
        Assert.Equal(requestedBooking.FromDateTimeUTC, dao.CapturedSearch.FromDateTimeUTC);
        Assert.Equal(requestedBooking.ToDateTimeUTC, dao.CapturedSearch.ToDateTimeUTC);
        Assert.Same(requestedBooking, dao.CapturedSearch.IgnoreBooking);
        Assert.Contains(BookingVO.BookingStatus.Active, dao.CapturedSearch.BookingStatusList);
        Assert.Contains(BookingVO.BookingStatus.CheckedIn, dao.CapturedSearch.BookingStatusList);
    }

    [Fact]
    public async Task CheckAvilableTables_RequestWindowEnclosesExistingBooking_ReservesMatchingTable()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Available };
        var floor = new FloorVO
        {
            TableList = new List<TableVO> { table }
        };
        var existingBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            BookingTable = table,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 0, 0, DateTimeKind.Utc)
        };
        var requestedBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            FromDateTimeUTC = new DateTime(2026, 12, 14, 17, 0, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { existingBooking }
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Equal(TableVO.TableStatus.Reserved, table.Status);
    }

    [Fact]
    public async Task CheckAvilableTables_RequestStartsAtExistingEnd_DoesNotReserveTable()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Available };
        var floor = new FloorVO { TableList = new List<TableVO> { table } };
        var existingBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            BookingTable = table,
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 0, 0, DateTimeKind.Utc)
        };
        var requestedBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            FromDateTimeUTC = new DateTime(2026, 12, 14, 19, 0, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { existingBooking }
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Equal(TableVO.TableStatus.Available, table.Status);
    }

    [Fact]
    public async Task CheckAvilableTables_ReservedRequestedTable_RemovesItsCurrentBookingAssignment()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Available };
        var floor = new FloorVO { TableList = new List<TableVO> { table } };
        var existingBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            BookingTable = table,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc)
        };
        var requestedBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            BookingTable = table,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { existingBooking }
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Equal(TableVO.TableStatus.Reserved, table.Status);
        Assert.Null(requestedBooking.BookingTable);
    }

    [Fact]
    public async Task CheckAvilableTables_NoMatchingBookings_MakesEveryTableAvailable()
    {
        var first = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Seated };
        var second = new TableVO { Id = Guid.NewGuid(), Name = "T2", Status = TableVO.TableStatus.Reserved };
        var floor = new FloorVO { TableList = new List<TableVO> { first, second } };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(
            new BookingVO { Id = Guid.NewGuid(), Restaurant = new RestaurantVO { Id = Guid.NewGuid() } },
            new List<FloorVO> { floor });

        Assert.Equal(TableVO.TableStatus.Available, first.Status);
        Assert.Equal(TableVO.TableStatus.Available, second.Status);
    }

    [Fact]
    public async Task GetAvailableStartTimes_90MinuteDuration_ExcludesOverlapAndOutsideHours()
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO
        {
            TableList = new List<TableVO> { table }
        };
        var restaurant = new RestaurantVO
        {
            Id = Guid.NewGuid(),
            Name = "Venue A",
            FloorList = new List<FloorVO> { floor },
            OpeningHourList =
            {
                new RestaurantHourVO
                {
                    Day = DayOfWeek.Monday,
                    OpenTime = new TimeOnly(10, 0),
                    CloseTime = new TimeOnly(22, 0)
                }
            }
        };
        floor.Restaurant = restaurant;
        var start = new DateTime(2099, 1, 4, 18, 30, 0, DateTimeKind.Unspecified);
        var requestedBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = restaurant,
            GuestCount = 2,
            TimeZoneInfo = TimeZoneInfo.Utc
        };
        requestedBooking.SetFromDateTimeLocalWithDuration(
            start,
            TimeSpan.FromMinutes(90));

        var existingBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = restaurant,
            BookingTable = table,
            FromDateTimeUTC = new DateTime(2099, 1, 4, 19, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2099, 1, 4, 20, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { existingBooking }
        };
        var sut = new BookingBE(dao);

        IList<TimeSpan> available = await sut.GetAvailableStartTimes(
            requestedBooking,
            new List<FloorVO> { floor },
            TimeSpan.FromMinutes(90));

        Assert.Contains(new TimeSpan(20, 30, 0), available);
        Assert.DoesNotContain(new TimeSpan(18, 30, 0), available);
        Assert.DoesNotContain(new TimeSpan(21, 0, 0), available);
    }

    [Fact]
    public async Task GetAvailableStartTimes_NoDuration_DefaultsTo60Minutes()
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO
        {
            TableList = new List<TableVO> { table }
        };
        var restaurant = new RestaurantVO
        {
            Id = Guid.NewGuid(),
            Name = "Venue A",
            OpeningHourList =
            {
                new RestaurantHourVO
                {
                    Day = DayOfWeek.Monday,
                    OpenTime = new TimeOnly(10, 0),
                    CloseTime = new TimeOnly(22, 0)
                }
            }
        };
        floor.Restaurant = restaurant;
        var requestedBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = restaurant,
            GuestCount = 2,
            TimeZoneInfo = TimeZoneInfo.Utc
        };
        requestedBooking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2099, 1, 4, 18, 30, 0, DateTimeKind.Unspecified));
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        IList<TimeSpan> available = await sut.GetAvailableStartTimes(
            requestedBooking,
            new List<FloorVO> { floor });

        Assert.Contains(new TimeSpan(21, 0, 0), available);
        Assert.DoesNotContain(new TimeSpan(21, 30, 0), available);
    }


    [Fact]
    public async Task CheckAvilableTables_PartySizeExceedsSelectedTableCapacity_ClearsSelectionAndKeepsTableAvailable()
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Selected
        };
        var floor = new FloorVO { TableList = new List<TableVO> { table } };
        var requestedBooking = new BookingVO
        {
            Id = Guid.Empty,
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            GuestCount = 5,
            BookingTable = table,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Null(requestedBooking.BookingTable);
        Assert.Equal(TableVO.TableStatus.Available, table.Status);
    }

    [Fact]
    public async Task CheckAvilableTables_PartySizeFitsSelectedTable_PreservesSelectionAndSynchronizesSelectedStatus()
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { TableList = new List<TableVO> { table } };
        var requestedBooking = new BookingVO
        {
            Id = Guid.Empty,
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            GuestCount = 4,
            BookingTable = table,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Same(table, requestedBooking.BookingTable);
        Assert.Equal(TableVO.TableStatus.Selected, table.Status);
    }

    private sealed class TableRecordingBookingDao : BookingDAO
    {
        public IList<BookingVO> SearchResults { get; set; } = new List<BookingVO>();
        public BookingSH? CapturedSearch { get; private set; }
        public int MergeCount { get; private set; }

        public override Task<BookingVO> GetBookingBy(Guid id)
            => Task.FromResult(new BookingVO());

        public override Task<IList<BookingVO>> GetBookingBy(BookingSH search)
        {
            CapturedSearch = search;
            return Task.FromResult(SearchResults);
        }

        public override Task<T> Merge<T>(T entity)
        {
            MergeCount++;
            return Task.FromResult(entity);
        }

        public override Task<int> Update<T>(
            T entity,
            string fieldName,
            object newValue,
            CancellationToken cancellationToken = default)
            => Task.FromResult(1);
    }
}
