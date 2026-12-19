using Business;
using Data.DAO;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Restaurant;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class BookingSearchTests
{
    [Fact]
    public async Task GetBookingBy_WithSearch_CapturesSearchAndAppliesTimeZoneToEveryBooking()
    {
        var restaurant = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var search = new BookingSH
        {
            Resturant = restaurant,
            Text = "Alice",
            TimeZoneInfo = TimeZoneInfo.Utc,
            BeforeDateTimeUTC = new DateTime(2026, 12, 14, 14, 0, 0, DateTimeKind.Utc),
            BookingStatusList =
            {
                BookingVO.BookingStatus.Active,
                BookingVO.BookingStatus.CheckedIn
            }
        };
        var first = new BookingVO { Id = Guid.NewGuid(), Reference = "BB-1" };
        var second = new BookingVO { Id = Guid.NewGuid(), Reference = "BB-2" };
        var dao = new SearchRecordingBookingDao
        {
            SearchResults = new List<BookingVO> { first, second }
        };
        var sut = new BookingBE(dao);

        var result = await sut.GetBookingBy(search);

        Assert.Same(search, dao.CapturedSearch);
        Assert.Equal(2, result.Count);
        Assert.Same(TimeZoneInfo.Utc, result[0].TimeZoneInfo);
        Assert.Same(TimeZoneInfo.Utc, result[1].TimeZoneInfo);
        Assert.Same(restaurant, search.Resturant);
        Assert.Equal("Alice", search.Text);
        Assert.Contains(BookingVO.BookingStatus.Active, search.BookingStatusList);
        Assert.Contains(BookingVO.BookingStatus.CheckedIn, search.BookingStatusList);
    }

    [Fact]
    public void BookingSH_DefaultStatusListIsEmptyAndCanBeReplacedWithOwnerStatuses()
    {
        var search = new BookingSH();

        Assert.Empty(search.BookingStatusList);

        search.BookingStatusList = new List<BookingVO.BookingStatus>
        {
            BookingVO.BookingStatus.Active,
            BookingVO.BookingStatus.Cancelled
        };

        Assert.Equal(
            new[]
            {
                BookingVO.BookingStatus.Active,
                BookingVO.BookingStatus.Cancelled
            },
            search.BookingStatusList);
    }

    [Fact]
    public void BookingSH_MyReservationsFilters_CaptureCustomerRestaurantDateTimeAndStatus()
    {
        var customer = new Data.VO.Customer.CustomerVO
        {
            Id = Guid.NewGuid(),
            Name = "Filter Guest"
        };
        var restaurant = new RestaurantVO
        {
            Id = Guid.NewGuid(),
            Name = "Window Venue"
        };
        var search = new BookingSH
        {
            Customer = customer,
            Resturant = restaurant,
            Date = new DateOnly(2026, 12, 14),
            FromTime = new TimeSpan(18, 30, 0),
            ToTime = new TimeSpan(19, 30, 0),
            Text = "Window 4",
            TimeZoneInfo = TimeZoneInfo.Utc,
            BookingStatusList =
            {
                BookingVO.BookingStatus.Active,
                BookingVO.BookingStatus.Past
            }
        };

        Assert.Same(customer, search.Customer);
        Assert.Same(restaurant, search.Resturant);
        Assert.Equal(new DateOnly(2026, 12, 14), search.Date);
        Assert.Equal(new TimeSpan(18, 30, 0), search.FromTime);
        Assert.Equal(new TimeSpan(19, 30, 0), search.ToTime);
        Assert.Equal("Window 4", search.Text);
        Assert.Contains(BookingVO.BookingStatus.Active, search.BookingStatusList);
        Assert.Contains(BookingVO.BookingStatus.Past, search.BookingStatusList);
    }

    [Fact]
    public void BookingSH_OverlapAndDuplicateSearch_CaptureRestaurantWindowTableAndIgnoredBooking()
    {
        var restaurant = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var bookingTable = new Data.VO.Operations.TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Window 4"
        };
        var ignoredBooking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Restaurant = restaurant,
            BookingTable = bookingTable
        };
        var search = new BookingSH
        {
            Resturant = restaurant,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc),
            IgnoreBooking = ignoredBooking,
            Text = "Window 4",
            BookingStatusList =
            {
                BookingVO.BookingStatus.Active,
                BookingVO.BookingStatus.CheckedIn
            }
        };

        Assert.Same(restaurant, search.Resturant);
        Assert.Equal(new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            search.FromDateTimeUTC);
        Assert.Equal(new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc),
            search.ToDateTimeUTC);
        Assert.Same(ignoredBooking, search.IgnoreBooking);
        Assert.Equal("Window 4", search.Text);
        Assert.Contains(BookingVO.BookingStatus.Active, search.BookingStatusList);
        Assert.Contains(BookingVO.BookingStatus.CheckedIn, search.BookingStatusList);
    }

    private sealed class SearchRecordingBookingDao : BookingDAO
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
    }
}
