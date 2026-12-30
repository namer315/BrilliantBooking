using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Restaurant;
using FDM;
using static BrilliantBooking.Components.Pages.HomeBase;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.Booking)]
[RouteAccess(UserVO.UserType.Client)]
public partial class PageBookingList
{
    private BookingFDM _fdm { get; set; } = new();
    private readonly BookingSH Search = new() { Route = MenuVO.NavigationRoutes.Booking };

    public IList<BookingVO> BookingList { get; private set; } = new List<BookingVO>();
    public BookingVO.BookingStatus BookingsTab { get; private set; } = BookingVO.BookingStatus.Active;
    public string LookupCode { get; set; } = "";
    public string StatusFilter { get; set; } = "All";
    public string TableFilter { get; set; } = "All";
    public DateTime? FilterDate { get; set; }
    public TimeOnly? FilterFromTime { get; set; }
    public TimeOnly? FilterToTime { get; set; }
    public DateTime? FilterFromDate { get; set; }
    public DateTime? FilterToDate { get; set; }
    public string DateRangePreset { get; set; } = "All";
    public string SortOption { get; set; } = "Newest";
    public string ViewMode { get; set; } = "Cards";
    public bool FiltersOpen { get; set; }
    public bool LookupAttempted { get; private set; }
    public bool LookupFound { get; private set; }
    public string LookupMessage { get; private set; } = string.Empty;

    //public bool IsCustomer => SessionService.HasValidSessionKeys;

    public IEnumerable<BookingVO> VisibleBookings
    {
        get
        {
            IEnumerable<BookingVO> query = BookingList.Where(booking =>
                BookingsTab == BookingVO.BookingStatus.Active
                    ? booking.Status == BookingVO.BookingStatus.Active
                    : booking.Status != BookingVO.BookingStatus.Active);

            if (!string.Equals(StatusFilter , "All" , StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse<BookingVO.BookingStatus>(StatusFilter , out var status))
            {
                query = query.Where(booking => booking.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(TableFilter)
                && !string.Equals(TableFilter , "All" , StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(booking =>
                    string.Equals(
                        booking.BookingTable?.Name ,
                        TableFilter ,
                        StringComparison.OrdinalIgnoreCase));
            }

            if (FilterFromDate.HasValue || FilterToDate.HasValue)
            {
                DateOnly? fromDate = FilterFromDate.HasValue
                    ? DateOnly.FromDateTime(FilterFromDate.Value)
                    : null;
                DateOnly? toDate = FilterToDate.HasValue
                    ? DateOnly.FromDateTime(FilterToDate.Value)
                    : null;

                if (fromDate.HasValue)
                {
                    query = query.Where(booking =>
                        DateOnly.FromDateTime(booking.FromDateTimeLocal) >= fromDate.Value);
                }
                if (toDate.HasValue)
                {
                    query = query.Where(booking =>
                        DateOnly.FromDateTime(booking.FromDateTimeLocal) <= toDate.Value);
                }
            }
            else if (FilterDate.HasValue)
            {
                query = query.Where(booking =>
                    DateOnly.FromDateTime(booking.FromDateTimeLocal)
                    == DateOnly.FromDateTime(FilterDate.Value));
            }

            if (FilterFromTime.HasValue)
            {
                query = query.Where(booking =>
                    booking.FromDateTimeLocal.TimeOfDay >= FilterFromTime.Value.ToTimeSpan());
            }
            if (FilterToTime.HasValue)
            {
                query = query.Where(booking =>
                    booking.FromDateTimeLocal.TimeOfDay <= FilterToTime.Value.ToTimeSpan());
            }

            IList<BookingVO> bookings = query.ToList();

            return SortOption switch
            {
                "Oldest" => bookings
                    .OrderBy(booking => booking.FromDateTimeLocal)
                    .ThenBy(booking => booking.Restaurant?.Name),
                "Completed" => bookings
                    .OrderBy(booking => booking.Status != BookingVO.BookingStatus.Completed)
                    .ThenByDescending(booking => booking.FromDateTimeLocal),
                "Cancelled" => bookings
                    .OrderBy(booking => booking.Status != BookingVO.BookingStatus.Cancelled)
                    .ThenByDescending(booking => booking.FromDateTimeLocal),
                _ => bookings
                    .OrderByDescending(booking => booking.FromDateTimeLocal)
                    .ThenBy(booking => booking.Restaurant?.Name)
            };
        }
    }

    public int HistoryCompletedCount => BookingList.Count(
        booking => booking.Status == BookingVO.BookingStatus.Completed);

    public int HistoryCancelledCount => BookingList.Count(
        booking => booking.Status == BookingVO.BookingStatus.Cancelled);

    public int HistoryCheckedInCount => BookingList.Count(
        booking => booking.Status == BookingVO.BookingStatus.CheckedIn);

    public int HistoryPastCount => BookingList.Count(
        booking => booking.Status == BookingVO.BookingStatus.Past);

    public bool HasActiveFilters =>
        (!string.Equals(StatusFilter, "All", StringComparison.OrdinalIgnoreCase))
        || (!string.Equals(TableFilter, "All", StringComparison.OrdinalIgnoreCase))
        || FilterDate.HasValue
        || FilterFromTime.HasValue
        || FilterToTime.HasValue
        || FilterFromDate.HasValue
        || FilterToDate.HasValue
        || !string.Equals(DateRangePreset, "All", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<string> TableOptions => BookingList
        .Select(booking => booking.BookingTable?.Name)
        .Where(name => !string.IsNullOrWhiteSpace(name))
        .Select(name => name!)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(name => name)
        .ToList();

    protected override async Task OnInitializedAsync()
    {
        
    }


    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            try
            {
                InitializeSearch();
                await dgSearch();
            }
            catch (Exception ex)
            {
                ShowException(ex);
            }
        }
    }

    private void InitializeSearch()
    {
        Search.Customer = Customer;
        Search.TimeZoneInfo = TimeZoneInfo;

        Search.PageSize = 1000;

        _= _fdm.ProcessSite();
    }

    private async Task dgSearch()
    {
        if (!IsCustomer) return;

        BookingList = await _fdm.GetBookingBy(Search).ShowProcessing(this);
        StateHasChanged();
        //var oceanGrill = new RestaurantVO { Id = Guid.NewGuid(), Name = "Ocean Grill & Raw Bar" };
        //var petitManoir = new RestaurantVO { Id = Guid.NewGuid(), Name = "Le Petit Manoir" };

        //BookingList = new List<BookingVO>()
        //{
        //    new BookingVO { Reference = "#TBL-8942-CPT", Restaurant = oceanGrill, Date = DateOnly.FromDateTime(DateTime.Today), Time = new(19, 30, 0), GuestCount = 4, TableName = "Table 04 (Ocean Window)", Status = BookingVO.BookingStatus.Active },
        //    new BookingVO { Reference = "#TBL-2041-FRN", Restaurant = petitManoir, Date = new(2026, 10, 14), Time = new(20, 0, 0), GuestCount = 2, TableName = "Chef's Counter C1", Status = BookingVO.BookingStatus.Past }
        //};
        //await Task.CompletedTask;
    }

    public void SetBookingsTab(BookingVO.BookingStatus tab) => BookingsTab = tab;

    public void ToggleFilters() => FiltersOpen = !FiltersOpen;

    public void SetDateRangePreset(string preset)
    {
        DateRangePreset = preset;
        FilterDate = null;

        DateTime today = DateTime.Today;
        FilterFromDate = preset switch
        {
            "30" => today.AddDays(-30),
            "90" => today.AddDays(-90),
            "Year" => new DateTime(today.Year, 1, 1),
            "Custom" => FilterFromDate,
            _ => null
        };
        FilterToDate = preset switch
        {
            "30" or "90" or "Year" => today,
            "Custom" => FilterToDate,
            _ => null
        };
    }

    public async Task CancelBooking(BookingVO booking)
    {
        BookingVO.BookingStatus previousStatus = booking.Status;
        booking.Status = BookingVO.BookingStatus.Cancelled;

        try
        {
            await _fdm
                .ChangeBookingStatus(booking , BookingVO.BookingStatus.Cancelled)
                .ShowProcessing(this , "Cancelling reservation");
            ShowMessage(
                $"Reservation {FormatReference(booking)} was cancelled." ,
                "Reservation cancelled");
            await dgSearch();
        }
        catch (Exception ex)
        {
            booking.Status = previousStatus;
            ShowException(ex);
        }
    }

    public void SetStatusFilter(string status) => StatusFilter = status;

    public void SetTableFilter(string table) => TableFilter = table;

    public void SetViewMode(string viewMode) => ViewMode = viewMode;

    public void SetSortOption(string sortOption) => SortOption = sortOption;

    public void ClearFilters()
    {
        StatusFilter = "All";
        TableFilter = "All";
        FilterDate = null;
        FilterFromTime = null;
        FilterToTime = null;
        FilterFromDate = null;
        FilterToDate = null;
        DateRangePreset = "All";
        SortOption = "Newest";
    }

    public void ModifyBooking(BookingVO booking) =>
        NavigationManager.NavigateToBooking(booking.Id, edit: true);

    public void RebookRestaurant(BookingVO booking) =>
        NavigationManager.NavigateToBooking(rebook: booking);

    public string FormatDate(DateTime date) =>
        date == DateTime.Today ? "Today" : date.ToString("d MMM yyyy");

    public string FormatTime(TimeSpan time) =>
        $"{time.Hours:00}:{time.Minutes:00}";

    public static string FormatReference(BookingVO booking)
    {
        if (!string.IsNullOrWhiteSpace(booking.ConfirmationCode))
            return booking.ConfirmationCode;
        if (!string.IsNullOrWhiteSpace(booking.Reference))
            return booking.Reference;
        return booking.Id == Guid.Empty
            ? "No reference"
            : booking.Id.ToString();
    }

    public static string GetStatusBadgeClass(BookingVO.BookingStatus status) =>
        status switch
        {
            BookingVO.BookingStatus.Active => "bg-apple-green/20 text-apple-green",
            BookingVO.BookingStatus.CheckedIn => "bg-sky-100 text-sky-700 dark:bg-sky-900/30 dark:text-sky-300",
            BookingVO.BookingStatus.Completed => "bg-emerald-100 text-emerald-700 dark:bg-emerald-900/30 dark:text-emerald-300",
            BookingVO.BookingStatus.Past => "bg-stone-200 text-stone-700 dark:bg-stone-800 dark:text-stone-300",
            BookingVO.BookingStatus.Cancelled => "bg-apple-red/10 text-apple-red",
            _ => "bg-stone-200 text-stone-600 dark:bg-stone-800 dark:text-stone-300"
        };

    public static string GetStatusIcon(BookingVO.BookingStatus status) =>
        status switch
        {
            BookingVO.BookingStatus.Active => "fa-calendar-check",
            BookingVO.BookingStatus.CheckedIn => "fa-person-walking",
            BookingVO.BookingStatus.Completed => "fa-circle-check",
            BookingVO.BookingStatus.Past => "fa-clock-rotate-left",
            BookingVO.BookingStatus.Cancelled => "fa-circle-xmark",
            _ => "fa-circle"
        };

    public Task LookupBooking()
    {
        var query = LookupCode.Trim();
        LookupAttempted = true;
        LookupFound = false;

        if (string.IsNullOrEmpty(query))
        {
            LookupMessage = "Enter a reference code or phone number.";
            return Task.CompletedTask;
        }

        string normalizedQuery = NormalizeLookupValue(query);
        string normalizedPhoneQuery = NormalizeLookupPhone(query);
        BookingVO? found = BookingList.FirstOrDefault(booking =>
            NormalizeLookupValue(FormatReference(booking)).Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(booking.Reference)
                && NormalizeLookupValue(booking.Reference).Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(booking.ConfirmationCode)
                && NormalizeLookupValue(booking.ConfirmationCode).Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(booking.Customer?.Phone)
                && !string.IsNullOrEmpty(normalizedPhoneQuery)
                && NormalizeLookupPhone(booking.Customer.Phone).Contains(normalizedPhoneQuery, StringComparison.OrdinalIgnoreCase)));

        if (found is null)
        {
            LookupMessage = $"No reservation found for “{query}”.";
            return Task.CompletedTask;
        }

        LookupFound = true;
        LookupMessage = $"{FormatReference(found)} · {found.Restaurant?.Name} · {FormatDate(found.FromDateTimeLocal)} at {FormatTime(found.FromDateTimeLocal.TimeOfDay)}";
        return Task.CompletedTask;
    }

    public void ClearLookup()
    {
        LookupCode = string.Empty;
        LookupAttempted = false;
        LookupFound = false;
        LookupMessage = string.Empty;
    }

    private static string NormalizeLookupValue(string value)
        => value.Trim().TrimStart('#').Replace(" ", string.Empty);

    private static string NormalizeLookupPhone(string value)
        => new(value.Where(char.IsDigit).ToArray());
}
