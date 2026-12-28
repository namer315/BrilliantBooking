using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Restaurant;
using FDM;
using Microsoft.JSInterop;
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
    public string ViewMode { get; set; } = "Cards";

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

            if (FilterDate.HasValue)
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

            return query
                .OrderBy(booking => booking.FromDateTimeLocal)
                .ThenBy(booking => booking.Restaurant?.Name);
        }
    }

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

    public void ClearFilters()
    {
        StatusFilter = "All";
        TableFilter = "All";
        FilterDate = null;
        FilterFromTime = null;
        FilterToTime = null;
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
        => string.IsNullOrWhiteSpace(booking.Reference)
            ? booking.Id.ToString()
            : booking.Reference;

    public async Task LookupBooking()
    {
        var query = LookupCode.Trim();
        if (string.IsNullOrEmpty(query)) return;

        var found = BookingList.FirstOrDefault(b =>
            (!string.IsNullOrEmpty(b.Reference) && b.Reference.Equals(query, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrEmpty(b.Customer?.Phone) && b.Customer.Phone == query));
        var message = found is not null
            ? $"Reservation Found!\n\nVenue: {found.Restaurant.Name}\nDate: {FormatDate(found.FromDateTimeLocal)} at {FormatTime(found.FromDateTimeLocal.TimeOfDay)}\nTable: {found.BookingTable?.Name}"
            : $"No active reservation found matching code: {query}";
        await JS.InvokeVoidAsync("alert", message);
    }
}
