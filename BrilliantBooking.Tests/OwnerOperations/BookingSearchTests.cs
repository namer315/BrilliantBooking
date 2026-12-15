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
