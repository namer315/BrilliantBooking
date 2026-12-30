using System.Reflection;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class MyReservationsTests
{
    [Fact]
    public void VisibleBookings_ActiveTab_ReturnsOnlyActiveBookings()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();
        var active = CreateBooking("BB-A", BookingVO.BookingStatus.Active);
        var past = CreateBooking("BB-P", BookingVO.BookingStatus.Past);
        var cancelled = CreateBooking("BB-C", BookingVO.BookingStatus.Cancelled);

        SetBookingList(sut, new List<BookingVO> { active, past, cancelled });

        sut.SetBookingsTab(BookingVO.BookingStatus.Active);

        Assert.Equal(new[] { active }, sut.VisibleBookings.ToArray());
    }

    [Fact]
    public void CancelledActiveBooking_MovesItFromActiveToHistoryAndClearsActiveView()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();
        var active = CreateBooking("BB-A", BookingVO.BookingStatus.Active);
        SetBookingList(sut, new List<BookingVO> { active });

        sut.SetBookingsTab(BookingVO.BookingStatus.Active);
        active.Status = BookingVO.BookingStatus.Cancelled;

        Assert.Equal(BookingVO.BookingStatus.Cancelled, active.Status);
        Assert.Empty(sut.VisibleBookings);

        sut.SetBookingsTab(BookingVO.BookingStatus.Past);
        Assert.Equal(new[] { active }, sut.VisibleBookings.ToArray());
    }

    [Fact]
    public void FormatDate_TodayAndFutureDate_ReturnReadableLabels()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();

        Assert.Equal("Today", sut.FormatDate(DateTime.Today));
        Assert.Equal(
            new DateTime(2026, 12, 14).ToString("d MMM yyyy"),
            sut.FormatDate(new DateTime(2026, 12, 14)));
    }

    [Fact]
    public void FormatTime_TimeSpan_ReturnsTwoDigitClockTime()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();

        Assert.Equal("18:30", sut.FormatTime(new TimeSpan(18, 30, 0)));
        Assert.Equal("07:05", sut.FormatTime(new TimeSpan(7, 5, 0)));
    }

    [Fact]
    public void MyReservationsSupportedFilters_ArePresentInPageAndOverlapSearch()
    {
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBookingList.razor.cs"));
        string searchSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Data",
                "Search",
                "BookingSH.cs"));
        string searchBaseSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Data",
                "Search",
                "SearchBase.cs"));
        string daoSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Data",
                "DAO",
                "BookingDAO.cs"));

        Assert.Contains("StatusFilter", pageSource);
        Assert.Contains("TableFilter", pageSource);
        Assert.Contains("FilterDate", pageSource);
        Assert.Contains("FilterFromTime", pageSource);
        Assert.Contains("FilterToTime", pageSource);
        Assert.Contains("ViewMode", pageSource);

        Assert.Contains("PaginationBaseWithNullableDate", searchSource);
        Assert.Contains("DateTime? FromDateTimeUTC", searchBaseSource);
        Assert.Contains("DateTime? ToDateTimeUTC", searchBaseSource);
        Assert.Contains("BookingVO IgnoreBooking", searchSource);
        Assert.Contains("IList<BookingVO.BookingStatus> BookingStatusList", searchSource);

        Assert.Contains("search.FromDateTimeUTC.HasValue", daoSource);
        Assert.Contains("search.ToDateTimeUTC.HasValue", daoSource);
        Assert.Contains("booking.FromDateTimeUTC < :toDate", daoSource);
        Assert.Contains("booking.ToDateTimeUTC > :fromDate", daoSource);
        Assert.Contains("search.IgnoreBooking", daoSource);
        Assert.Contains("search.BookingStatusList", daoSource);
    }

    [Fact]
    public void MyReservationsFilterControlsAndViewModes_ArePresent()
    {
        string razorSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBookingList.razor"));
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBookingList.razor.cs"));

        Assert.Contains("@bind=\"FilterDate\"", razorSource);
        Assert.Contains("@bind=\"FilterFromTime\"", razorSource);
        Assert.Contains("@bind=\"FilterToTime\"", razorSource);
        Assert.Contains("@bind=\"TableFilter\"", razorSource);
        Assert.Contains("@bind=\"StatusFilter\"", razorSource);
        Assert.Contains("\"Cards\"", razorSource);
        Assert.Contains("\"Table\"", razorSource);
        Assert.Contains("\"Timeline\"", razorSource);
        Assert.Contains("Clear filters", razorSource);
        Assert.Contains("Last 30 days", razorSource);
        Assert.Contains("Filters", razorSource);
        Assert.Contains("Sort", razorSource);
        Assert.Contains("Book again", razorSource);
        Assert.Contains("LookupAttempted", razorSource);

        Assert.Contains("SetStatusFilter", pageSource);
        Assert.Contains("SetTableFilter", pageSource);
        Assert.Contains("ClearFilters", pageSource);
        Assert.Contains("SetViewMode", pageSource);
        Assert.Contains("SetDateRangePreset", pageSource);
        Assert.Contains("FilterFromDate", pageSource);
        Assert.Contains("SortOption", pageSource);
        Assert.Contains("FormatReference", pageSource);
    }

    [Fact]
    public void FormatReference_PrefersConfirmationCodeAndFallsBackSafely()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();
        var booking = CreateBooking("LEGACY-1", BookingVO.BookingStatus.Past);
        booking.ConfirmationCode = "#TBL-0042-CPT";

        Assert.Equal("#TBL-0042-CPT", BrilliantBooking.Components.Pages.PageBookingList.FormatReference(booking));

        booking.ConfirmationCode = string.Empty;
        Assert.Equal("LEGACY-1", BrilliantBooking.Components.Pages.PageBookingList.FormatReference(booking));

        booking.Reference = string.Empty;
        Assert.Equal(booking.Id.ToString(), BrilliantBooking.Components.Pages.PageBookingList.FormatReference(booking));
    }

    [Fact]
    public void DateRangePreset_LastThirtyDaysSetsInclusiveRange()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();

        sut.SetDateRangePreset("30");

        Assert.Equal("30", sut.DateRangePreset);
        Assert.Equal(DateTime.Today.AddDays(-30), sut.FilterFromDate);
        Assert.Equal(DateTime.Today, sut.FilterToDate);
    }

    [Fact]
    public void VisibleBookings_SortOptionsOrderNewestAndOldestFirst()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();
        var older = CreateBooking("OLDER", BookingVO.BookingStatus.Completed);
        older.FromDateTimeUTC = new DateTime(2026, 12, 1, 18, 30, 0, DateTimeKind.Utc);
        older.ToDateTimeUTC = older.FromDateTimeUTC.AddHours(1);
        var newer = CreateBooking("NEWER", BookingVO.BookingStatus.Cancelled);
        newer.FromDateTimeUTC = new DateTime(2026, 12, 20, 18, 30, 0, DateTimeKind.Utc);
        newer.ToDateTimeUTC = newer.FromDateTimeUTC.AddHours(1);

        SetBookingList(sut, new List<BookingVO> { older, newer });
        sut.SetBookingsTab(BookingVO.BookingStatus.Past);
        sut.SortOption = "Newest";
        Assert.Equal(new[] { newer, older }, sut.VisibleBookings.ToArray());

        sut.SortOption = "Oldest";
        Assert.Equal(new[] { older, newer }, sut.VisibleBookings.ToArray());
    }

    [Fact]
    public void LookupBooking_MatchesConfirmationCodeOrPhone()
    {
        var sut = new BrilliantBooking.Components.Pages.PageBookingList();
        var booking = CreateBooking("LEGACY-1", BookingVO.BookingStatus.Past);
        booking.ConfirmationCode = "#TBL-0042-CPT";
        booking.Customer = new CustomerVO { Phone = "+27 82 123 4567" };
        SetBookingList(sut, new List<BookingVO> { booking });

        sut.LookupCode = "0042";
        sut.LookupBooking();

        Assert.True(sut.LookupAttempted);
        Assert.True(sut.LookupFound);
        Assert.Contains("#TBL-0042-CPT", sut.LookupMessage);

        sut.LookupCode = "27821234567";
        sut.LookupBooking();
        Assert.True(sut.LookupFound);
    }

    private static BookingVO CreateBooking(string reference, BookingVO.BookingStatus status)
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Table 4",
            Capacity = 4,
            GuestCount = 4
        };
        var booking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Reference = reference,
            Status = status,
            GuestCount = 4,
            BookingTable = table,
            Restaurant = new RestaurantVO
            {
                Id = Guid.NewGuid(),
                Name = "Venue A"
            },
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc),
            TimeZoneInfo = TimeZoneInfo.Utc
        };
        return booking;
    }

    private static void SetBookingList(
        BrilliantBooking.Components.Pages.PageBookingList page,
        IList<BookingVO> bookings)
    {
        PropertyInfo property = typeof(BrilliantBooking.Components.Pages.PageBookingList)
            .GetProperty(
                "BookingList",
                BindingFlags.Instance | BindingFlags.Public)!;
        property.SetValue(page, bookings);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BrilliantBooking.slnx")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException(
            "Repository root containing BrilliantBooking.slnx was not found.");
    }
}
