using Business;
using Data.DAO;
using Data.DTO;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;
using Data;
using Moq;
using NHibernate;
using System.Reflection;

namespace BrilliantBooking.Tests.OwnerOperations;

[Collection("NHibernate static session tests")]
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
    public async Task CheckAvilableTables_NoSelection_AutomaticallySelectsSmallestSuitableAvailableTable()
    {
        var tableForTwo = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T2",
            GuestCount = 2,
            Status = TableVO.TableStatus.Available
        };
        var tableForFour = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T4",
            GuestCount = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { TableList = new List<TableVO> { tableForFour, tableForTwo } };
        var requestedBooking = new BookingVO
        {
            Id = Guid.Empty,
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            GuestCount = 2,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Same(tableForTwo, requestedBooking.BookingTable);
        Assert.Equal(TableVO.TableStatus.Selected, tableForTwo.Status);
        Assert.Equal(TableVO.TableStatus.Available, tableForFour.Status);
    }

    [Fact]
    public async Task CheckAvilableTables_SelectionIsTooSmall_AutomaticallySelectsNextSuitableTable()
    {
        var smallTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T2",
            GuestCount = 2,
            Status = TableVO.TableStatus.Selected
        };
        var largeTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T6",
            GuestCount = 6,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { TableList = new List<TableVO> { smallTable, largeTable } };
        var requestedBooking = new BookingVO
        {
            Id = Guid.Empty,
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            GuestCount = 5,
            BookingTable = smallTable,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Same(largeTable, requestedBooking.BookingTable);
        Assert.Equal(TableVO.TableStatus.Available, smallTable.Status);
        Assert.Equal(TableVO.TableStatus.Selected, largeTable.Status);
    }

    [Fact]
    public async Task CheckAvilableTables_ValidSelectionExists_PreservesManualTable()
    {
        var preferredTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T6",
            GuestCount = 6,
            Status = TableVO.TableStatus.Available
        };
        var smallerTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T4",
            GuestCount = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { TableList = new List<TableVO> { smallerTable, preferredTable } };
        var requestedBooking = new BookingVO
        {
            Id = Guid.Empty,
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            GuestCount = 4,
            BookingTable = preferredTable,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO>()
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Same(preferredTable, requestedBooking.BookingTable);
        Assert.Equal(TableVO.TableStatus.Selected, preferredTable.Status);
        Assert.Equal(TableVO.TableStatus.Available, smallerTable.Status);
    }

    [Fact]
    public async Task CheckAvilableTables_NoSuitableTable_RemainsUnselected()
    {
        var smallTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T2",
            GuestCount = 2,
            Status = TableVO.TableStatus.Available
        };
        var reservedTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T6",
            GuestCount = 6,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO { TableList = new List<TableVO> { smallTable, reservedTable } };
        var existingBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            BookingTable = reservedTable,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc)
        };
        var requestedBooking = new BookingVO
        {
            Id = Guid.Empty,
            Restaurant = new RestaurantVO { Id = Guid.NewGuid() },
            GuestCount = 5,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc)
        };
        var dao = new TableRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { existingBooking }
        };
        var sut = new BookingBE(dao);

        await sut.CheckAvilableTables(requestedBooking, new List<FloorVO> { floor });

        Assert.Null(requestedBooking.BookingTable);
        Assert.Equal(TableVO.TableStatus.Available, smallTable.Status);
        Assert.Equal(TableVO.TableStatus.Reserved, reservedTable.Status);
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

    [Fact]
    public async Task GetAvailableStartTimesForRestaurants_MoreThanTenOverlappingBookingsAndMultipleRestaurants_UsesBatchResults()
    {
        var restaurantA = Guid.Parse("30000000-0000-0000-0000-000000000001");
        var restaurantB = Guid.Parse("30000000-0000-0000-0000-000000000002");
        var tableA = Guid.Parse("31000000-0000-0000-0000-000000000001");
        var tableB = Guid.Parse("31000000-0000-0000-0000-000000000002");
        var date = new DateOnly(2099, 1, 4);

        var restaurantDao = new RecordingAvailabilityRestaurantDao
        {
            Restaurants =
            [
                new RestaurantAvailabilityDTO
                {
                    RestaurantId = restaurantA,
                    Hours =
                    {
                        new RestaurantHourAvailabilityDTO
                        {
                            Day = date.DayOfWeek,
                            OpenTime = new TimeSpan(18, 0, 0),
                            CloseTime = new TimeSpan(21, 0, 0)
                        }
                    },
                    Tables =
                    {
                        new TableAvailabilityDTO { TableId = tableA, Capacity = 4 }
                    }
                },
                new RestaurantAvailabilityDTO
                {
                    RestaurantId = restaurantB,
                    Hours =
                    {
                        new RestaurantHourAvailabilityDTO
                        {
                            Day = date.DayOfWeek,
                            OpenTime = new TimeSpan(12, 0, 0),
                            CloseTime = new TimeSpan(14, 0, 0)
                        }
                    },
                    Tables =
                    {
                        new TableAvailabilityDTO { TableId = tableB, Capacity = 6 }
                    }
                }
            ]
        };
        var bookingDao = new RecordingAvailabilityBookingDao
        {
            Bookings = Enumerable.Range(0, 12)
                .Select(index => new BookingAvailabilityDTO
                {
                    RestaurantId = restaurantA,
                    TableId = tableA,
                    FromDateTimeUTC = new DateTime(date.Year, date.Month, date.Day, 18, 30, 0, DateTimeKind.Utc),
                    ToDateTimeUTC = new DateTime(date.Year, date.Month, date.Day, 19, 30, 0, DateTimeKind.Utc)
                })
                .ToList()
        };
        using var sessionScope = new DedicatedSessionScope();
        var sut = new BookingBE(bookingDao, restaurantDao);

        IReadOnlyDictionary<Guid, IList<TimeSpan>> result =
            await sut.GetAvailableStartTimesForRestaurants(
                [restaurantA, restaurantB],
                date,
                4,
                TimeSpan.FromHours(1),
                TimeZoneInfo.Utc);

        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(new TimeSpan(18, 0, 0), result[restaurantA]);
        Assert.DoesNotContain(new TimeSpan(18, 30, 0), result[restaurantA]);
        Assert.DoesNotContain(new TimeSpan(19, 0, 0), result[restaurantA]);
        Assert.Contains(new TimeSpan(19, 30, 0), result[restaurantA]);
        Assert.Contains(new TimeSpan(20, 0, 0), result[restaurantA]);
        Assert.Equal(
            new[] { new TimeSpan(12, 0, 0), new TimeSpan(12, 30, 0), new TimeSpan(13, 0, 0) },
            result[restaurantB]);
        Assert.Equal(1, restaurantDao.CallCount);
        Assert.Equal(1, bookingDao.CallCount);
        Assert.Equal(
            new[] { restaurantA, restaurantB },
            restaurantDao.CapturedIds);
        Assert.Equal(
            new[] { restaurantA, restaurantB },
            bookingDao.CapturedIds);
        Assert.Contains(BookingVO.BookingStatus.Active, bookingDao.CapturedStatuses);
        Assert.Contains(BookingVO.BookingStatus.CheckedIn, bookingDao.CapturedStatuses);
        sessionScope.DedicatedSession.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    public async Task GetAvailableStartTimesForRestaurants_CapacityAndClosedHours_ReturnEmptyForThoseRestaurants()
    {
        var capacityRestaurant = Guid.Parse("32000000-0000-0000-0000-000000000001");
        var closedRestaurant = Guid.Parse("32000000-0000-0000-0000-000000000002");
        var date = new DateOnly(2099, 1, 4);
        var restaurantDao = new RecordingAvailabilityRestaurantDao
        {
            Restaurants =
            [
                new RestaurantAvailabilityDTO
                {
                    RestaurantId = capacityRestaurant,
                    Hours =
                    {
                        new RestaurantHourAvailabilityDTO
                        {
                            Day = date.DayOfWeek,
                            OpenTime = new TimeSpan(18, 0, 0),
                            CloseTime = new TimeSpan(21, 0, 0)
                        }
                    },
                    Tables =
                    {
                        new TableAvailabilityDTO
                        {
                            TableId = Guid.Parse("33000000-0000-0000-0000-000000000001"),
                            Capacity = 3
                        }
                    }
                },
                new RestaurantAvailabilityDTO
                {
                    RestaurantId = closedRestaurant,
                    Hours =
                    {
                        new RestaurantHourAvailabilityDTO
                        {
                            Day = date.DayOfWeek,
                            IsClosed = true
                        }
                    }
                }
            ]
        };
        var bookingDao = new RecordingAvailabilityBookingDao();
        using var sessionScope = new DedicatedSessionScope();
        var sut = new BookingBE(bookingDao, restaurantDao);

        IReadOnlyDictionary<Guid, IList<TimeSpan>> result =
            await sut.GetAvailableStartTimesForRestaurants(
                [capacityRestaurant, closedRestaurant],
                date,
                4,
                TimeSpan.FromHours(1),
                TimeZoneInfo.Utc);

        Assert.Empty(result[capacityRestaurant]);
        Assert.Empty(result[closedRestaurant]);
        sessionScope.DedicatedSession.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    public async Task GetAvailableStartTimesForRestaurant_DelegatesToBatchAndPreservesReturnedSlots()
    {
        var restaurantId = Guid.Parse("34000000-0000-0000-0000-000000000001");
        var bookingBE = new RecordingBatchBookingBE();
        var date = new DateOnly(2099, 1, 4);
        var zone = TimeZoneInfo.Utc;
        var duration = TimeSpan.FromMinutes(90);

        IList<TimeSpan> result =
            await bookingBE.GetAvailableStartTimesForRestaurant(
                restaurantId,
                date,
                3,
                duration,
                zone);

        Assert.Equal(
            new[] { new TimeSpan(18, 0, 0), new TimeSpan(18, 30, 0) },
            result);
        Assert.Equal(new[] { restaurantId }, bookingBE.CapturedIds);
        Assert.Equal(date, bookingBE.CapturedDate);
        Assert.Equal(3, bookingBE.CapturedPartySize);
        Assert.Equal(duration, bookingBE.CapturedDuration);
        Assert.Same(zone, bookingBE.CapturedZone);
    }

    private sealed class RecordingAvailabilityRestaurantDao : RestaurantDAO
    {
        public IList<RestaurantAvailabilityDTO> Restaurants { get; set; } =
            new List<RestaurantAvailabilityDTO>();
        public int CallCount { get; private set; }
        public IReadOnlyList<Guid> CapturedIds { get; private set; } =
            Array.Empty<Guid>();

        public override Task<IList<RestaurantAvailabilityDTO>> GetRestaurantsForAvailabilityBy(
            IReadOnlyList<Guid> restaurantIds)
        {
            CallCount++;
            CapturedIds = restaurantIds.ToArray();
            return Task.FromResult(Restaurants);
        }
    }

    private sealed class RecordingAvailabilityBookingDao : BookingDAO
    {
        public IList<BookingAvailabilityDTO> Bookings { get; set; } =
            new List<BookingAvailabilityDTO>();
        public int CallCount { get; private set; }
        public IReadOnlyList<Guid> CapturedIds { get; private set; } =
            Array.Empty<Guid>();
        public IList<BookingVO.BookingStatus> CapturedStatuses { get; private set; } =
            new List<BookingVO.BookingStatus>();

        public override Task<IList<BookingAvailabilityDTO>> GetBookingAvailabilityBy(
            IReadOnlyList<Guid> restaurantIds,
            DateTime fromUtc,
            DateTime toUtc,
            IList<BookingVO.BookingStatus> statuses)
        {
            CallCount++;
            CapturedIds = restaurantIds.ToArray();
            CapturedStatuses = statuses.ToList();
            return Task.FromResult(Bookings);
        }
    }

    private sealed class RecordingBatchBookingBE : BookingBE
    {
        public IReadOnlyList<Guid> CapturedIds { get; private set; } =
            Array.Empty<Guid>();
        public DateOnly CapturedDate { get; private set; }
        public int CapturedPartySize { get; private set; }
        public TimeSpan? CapturedDuration { get; private set; }
        public TimeZoneInfo? CapturedZone { get; private set; }

        public override Task<IReadOnlyDictionary<Guid, IList<TimeSpan>>>
            GetAvailableStartTimesForRestaurants(
                IReadOnlyList<Guid> restaurantIds,
                DateOnly date,
                int partySize,
                TimeSpan? diningDuration,
                TimeZoneInfo zone,
                CancellationToken cancellationToken = default)
        {
            CapturedIds = restaurantIds.ToArray();
            CapturedDate = date;
            CapturedPartySize = partySize;
            CapturedDuration = diningDuration;
            CapturedZone = zone;

            IReadOnlyDictionary<Guid, IList<TimeSpan>> result =
                restaurantIds.ToDictionary(
                    id => id,
                    _ => (IList<TimeSpan>)new[]
                    {
                        new TimeSpan(18, 0, 0),
                        new TimeSpan(18, 30, 0)
                    });
            return Task.FromResult(result);
        }
    }

    private sealed class DedicatedSessionScope : IDisposable
    {
        private readonly FieldInfo _factoryField;
        private readonly object? _oldFactory;
        private readonly AsyncLocal<ISession> _asyncLocal;
        private readonly ISession? _oldSession;

        public Mock<ISession> PreviousSession { get; }
        public Mock<ISession> DedicatedSession { get; }

        public DedicatedSessionScope()
        {
            _factoryField = typeof(NHibernateSessionFactory).GetField(
                "_sessionFactory",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            _oldFactory = _factoryField.GetValue(null);
            _asyncLocal = (AsyncLocal<ISession>)typeof(NHibernateRepository).GetField(
                "_session",
                BindingFlags.Static | BindingFlags.NonPublic)!
                .GetValue(null)!;
            _oldSession = _asyncLocal.Value;

            PreviousSession = new Mock<ISession>();
            PreviousSession.SetupGet(x => x.IsOpen).Returns(true);
            DedicatedSession = new Mock<ISession>();
            DedicatedSession.SetupGet(x => x.IsOpen).Returns(true);

            var factory = new Mock<ISessionFactory>();
            factory.SetupGet(x => x.IsClosed).Returns(false);
            factory.Setup(x => x.OpenSession()).Returns(DedicatedSession.Object);

            _factoryField.SetValue(null, factory.Object);
            _asyncLocal.Value = PreviousSession.Object;
        }

        public void Dispose()
        {
            _asyncLocal.Value = _oldSession!;
            _factoryField.SetValue(null, _oldFactory);
        }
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
