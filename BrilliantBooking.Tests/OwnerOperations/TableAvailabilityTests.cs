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

    private sealed class TableRecordingBookingDao : BookingDAO
    {
        public IList<BookingVO> SearchResults { get; set; } = new List<BookingVO>();
        public BookingSH? CapturedSearch { get; private set; }

        public override Task<BookingVO> GetBookingBy(Guid id)
            => Task.FromResult(new BookingVO());

        public override Task<IList<BookingVO>> GetBookingBy(BookingSH search)
        {
            CapturedSearch = search;
            return Task.FromResult(SearchResults);
        }

        public override Task<T> Merge<T>(T entity) => Task.FromResult(entity);

        public override Task<int> Update<T>(
            T entity,
            string fieldName,
            object newValue,
            CancellationToken cancellationToken = default)
            => Task.FromResult(1);
    }
}
