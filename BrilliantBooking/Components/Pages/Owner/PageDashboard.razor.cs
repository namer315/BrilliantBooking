using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.DTO;
using Data.Extensions;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using System.Globalization;
using System.Text;
using BrilliantBooking.Components.Controls;
using BrilliantBooking.Components.Pages;
using static Data.VO.MenuVO;
using static Data.VO.Operations.ArrivalVO;

namespace BrilliantBooking.Components.Pages.Owner;

[NavigationRoute(NavigationRoutes.Dashboard)]
[RouteAccess(UserVO.UserType.Owner)]
public partial class PageDashboard : PageBase, IDisposable
{
    private DashboardFDM _fdm = new();
    [Inject] private IMessageBoxService _messageBox { get; set; } = default!;
    //private readonly DashboardSH Search = new();
    private readonly BookingSH Search = new() { Route = MenuVO.NavigationRoutes.Dashboard , BookingStatusList = DefaultStatus };

    private IList<RestaurantVO> ResturantList = new List<RestaurantVO>();
    private IList<BookingVO> BookingList = new List<BookingVO>();
    private IList<BookingVO> OperationsBookingList = new List<BookingVO>();
    private IList<ArrivalVO> ArrivalList = new List<ArrivalVO>();

    private int _selectedVenueIndex;
    private int _selectedFloorIndex;
    private ArrivalVO? _selectedArrival;
    private bool _isArrivalDialogOpen;
    private BookingVO? _selectedBooking;
    private Guid? _highlightedTableId;
    private bool _isBookingDetailOpen;
    private readonly HashSet<Guid> _selectedBookingIds = new();
    private OperationsView _lowerView = OperationsView.Floor;
    private CancellationTokenSource? _searchDebounceCts;
    private readonly SemaphoreSlim _searchLock = new(1, 1);
    private long _searchVersion;
    private long _bookingTotalRecords;
    private long BookingPageCount => _bookingTotalRecords == 0 ? 0 : (_bookingTotalRecords - 1) / Search.PageSize + 1;
    private bool _isSearching;

    private enum OperationsView
    {
        Floor,
        Arrivals
    }

    private static IReadOnlyList<BookingVO.BookingStatus> BookingStatuses { get; } =
        new[]
        {
            BookingVO.BookingStatus.Active,
            BookingVO.BookingStatus.CheckedIn,
            BookingVO.BookingStatus.Completed,
            BookingVO.BookingStatus.Cancelled
        };
    private static IList<BookingVO.BookingStatus> DefaultStatus => new List<BookingVO.BookingStatus>()
    {
            BookingVO.BookingStatus.Active,
            BookingVO.BookingStatus.CheckedIn,
    };

    private IList<FloorVO> FloorList { get; set; } = new List<FloorVO>();
    private FloorVO? SelectedFloor => FloorList.Count > 0 && _selectedFloorIndex < FloorList.Count
        ? FloorList[_selectedFloorIndex]
        : null;
    private IList<TableVO> TableList => SelectedFloor?.TableList ?? new List<TableVO>();

    private BookingDashboardSummaryDTO BookingSummary { get; set; } = new();

    private int ActiveTableCount => FloorList.SelectMany(floor => floor.TableList).Count(table => table.Status == TableVO.TableStatus.Seated);
    private int ReservedTableCount => FloorList.SelectMany(floor => floor.TableList).Count(table => table.Status == TableVO.TableStatus.Reserved);
    private string NextArrivalTime => ArrivalList is not { Count: > 0 } ? "--:--" : ArrivalList.Min(arrival => arrival.Time).ToString(@"hh\:mm");
    private IReadOnlyList<BookingVO> AttentionBookings =>
        BookingSummary.LateBookings.ToList();
    private string AttentionSummary => AttentionBookings.Count switch
    {
        0 => "No immediate booking exceptions",
        1 => "1 booking is at least 15 minutes late",
        _ => $"{AttentionBookings.Count} bookings are at least 15 minutes late"
    };

    private string ActiveFilterSummary
    {
        get
        {
            var filters = new List<string>();
            if (!string.IsNullOrWhiteSpace(Search.Text))
                filters.Add($"Search: {Search.Text.Trim()}");
            if (!Search.FromDateTimeLocal.HasValue && !Search.ToDateTimeLocal.HasValue)
                filters.Add("All dates");
            if (Search.FromDateTimeLocal.HasValue)
                filters.Add(Search.FromDateTimeLocal.Value.Date == TimeZoneInfo.LocalNow.Date
                    ? "Today"
                    : Search.FromDateTimeLocal.Value.ToString("dd MMM yyyy"));
            if (Search.ToDateTimeLocal.HasValue)
                filters.Add($"Through {Search.ToDateTimeLocal.Value:dd MMM yyyy}");
            if (Search.BookingStatusList.Count > 0)
                filters.Add(string.Join(", ", Search.BookingStatusList.Select(GetBookingStatusLabel)));
            else
                filters.Add("All statuses");
            return string.Join(" · ", filters);
        }
    }

    private int StatusPercentage(int count) =>
        BookingSummary.TotalBookings == 0 ? 0 : count * 100 / BookingSummary.TotalBookings;

    private IReadOnlyList<BookingVO> SelectedBookings =>
        BookingList
            .Where(booking => _selectedBookingIds.Contains(booking.Id))
            .ToList();

    private bool AreAllVisibleBookingsSelected =>
        BookingList.Count > 0
        && BookingList.All(booking => _selectedBookingIds.Contains(booking.Id));

    protected override async Task OnInitializedAsync()
    {

    }


    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                await beginEdit();
                await dgSearch();
                StateHasChanged();
            }
            catch (Exception ex)
            {
                ShowException(ex);
            }
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private async Task dgSearch()
    {
        await _searchLock.WaitAsync();
        try
        {
            var version = _searchVersion;
            var search = new BookingSH
            {
                Resturant = Search.Resturant,
                Route = Search.Route,
                TimeZoneInfo = TimeZoneInfo,
                Text = Search.Text,
                FromDateTimeUTC = Search.FromDateTimeUTC,
                ToDateTimeUTC = Search.ToDateTimeUTC,
                PageNumber = Search.PageNumber,
                PageSize = Search.PageSize,
                BookingStatusList = Search.BookingStatusList.ToList()
            };
            var data = await Task.Run(async () =>
            {
                var floors = (await _fdm.GetFloorListBy(search.Resturant))
                    .Where(x => x.TableList is { Count: > 0 })
                    .ToList();
                var bookings = await _fdm.GetBookingList(search);
                if (bookings.Count == 0 && search.PageNumber > 1 && search.TotalRecords > 0)
                {
                    search.PageNumber = (int)search.PageCount;
                    bookings = await _fdm.GetBookingList(search);
                }
                var localToday = TimeZoneInfo.LocalNow.Date;
                var operationsSearch = new BookingSH
                {
                    Resturant = search.Resturant,
                    Route = MenuVO.NavigationRoutes.Dashboard,
                    TimeZoneInfo = TimeZoneInfo,
                    FromDateTimeLocal = localToday,
                    ToDateTimeLocal = localToday.AddDays(1),
                    PageSize = int.MaxValue
                };
                var operationsBookings = await _fdm.GetBookingList(operationsSearch);
                var arrivals = await _fdm.GetOperationsArrivalsAsync(search.Resturant);
                _fdm.LinkSeatedArrivalsToTables(
                    floors.SelectMany(floor => floor.TableList).ToList(),
                    arrivals);
                var summary = await _fdm.GetBookingSummary(
                    operationsBookings.Where(booking => booking.FromDateTimeLocal.Date == localToday).ToList(),
                    operationsSearch);

                _ = _fdm.ProcessSite();
                return (floors, bookings, operationsBookings, arrivals, summary);
            }).ShowProcessing(this);

            if (version != _searchVersion)
                return;
            FloorList = data.floors;
            BookingList = data.bookings;
            OperationsBookingList = data.operationsBookings;
            ArrivalList = data.arrivals;
            BookingSummary = data.summary;
            Search.PageNumber = search.PageNumber;
            _bookingTotalRecords = search.TotalRecords;
            if (_selectedFloorIndex >= FloorList.Count)
                _selectedFloorIndex = 0;
            _selectedBookingIds.RemoveWhere(id => BookingList.All(booking => booking.Id != id));
            if (_selectedBooking is not null)
            {
                _selectedBooking = BookingList.Concat(OperationsBookingList)
                    .FirstOrDefault(booking => booking.Id == _selectedBooking.Id);
                if (_selectedBooking is null)
                    _isBookingDetailOpen = false;
            }
            ApplyActiveBookingReservations(DateTime.UtcNow);
        }
        finally
        {
            _searchLock.Release();
        }
    }

    private void ApplyActiveBookingReservations(DateTime now)
        => _fdm.ApplyFloorStatuses(FloorList.SelectMany(floor => floor.TableList),
            OperationsBookingList, ArrivalList, now);

    private async Task beginEdit()
    {
        Search.TimeZoneInfo = TimeZoneInfo;
        Search.FromDateTimeLocal = TimeZoneInfo.LocalNow.Date;
        Search.ToDateTimeLocal = TimeZoneInfo.LocalNow.Date.ToEndOfDay();

        ResturantList = await _fdm.GetResturantList();

        if (ResturantList is not { Count: > 0 })
            NavigateToNew(MenuVO.NavigationRoutes.Resturant);

        Search.Resturant = ResturantList.FirstOrDefault();
        _selectedVenueIndex = 0;
    }

    private async Task OnVenueChanged(ChangeEventArgs args)
    {
        if (ResturantList is { Count: > 0 } && Guid.TryParse(args.Value?.ToString() , out Guid resturantId))
        {
            Search.Resturant = ResturantList.FirstOrDefault(x => x.Id == resturantId);
            _searchVersion++;
            Search.PageNumber = 1;
            _highlightedTableId = null;
            _selectedFloorIndex = 0;
            _selectedVenueIndex = ResturantList
                .Select((restaurant , index) => (restaurant , index))
                .FirstOrDefault(item => item.restaurant.Id == resturantId).index;
            await dgSearch();
        }
    }

    private void SelectFloor(int floorIndex)
    {
        if (floorIndex >= 0 && floorIndex < FloorList.Count)
        {
            _selectedFloorIndex = floorIndex;
        }
    }

    #region Booking Management

    private async Task OnBookingTextChanged(ChangeEventArgs args)
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
        var debounce = new CancellationTokenSource();
        _searchDebounceCts = debounce;

        Search.Text = args.Value?.ToString() ?? string.Empty;
        _searchVersion++;
        Search.PageNumber = 1;
        _isSearching = true;
        StateHasChanged();

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(1), debounce.Token);
            await RefreshBooking();
        }
        catch (TaskCanceledException)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(_searchDebounceCts, debounce))
            {
                _isSearching = false;
                await InvokeAsync(StateHasChanged);
            }
        }
    }

    private async Task ClearBookingSearchAsync()
    {
        _searchDebounceCts?.Cancel();
        Search.Text = string.Empty;
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private async Task OnFromDateChanged(ChangeEventArgs args)
    {
        Search.FromDateTimeLocal = args.Value.ParseDateTimeOrNull();
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private async Task OnToDateChanged(ChangeEventArgs args)
    {
        Search.ToDateTimeLocal = args.Value.ParseDateTimeOrNull().ToEndOfDay();
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private async Task ResetBookingFiltersAsync()
    {
        _searchDebounceCts?.Cancel();
        Search.Text = string.Empty;
        Search.FromDateTimeLocal = TimeZoneInfo.LocalNow.Date;
        Search.ToDateTimeLocal = TimeZoneInfo.LocalNow.Date.ToEndOfDay();
        Search.BookingStatusList = DefaultStatus;
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private async Task SearchAllBookingsAsync()
    {
        Search.FromDateTimeLocal = null;
        Search.ToDateTimeLocal = null;
        Search.BookingStatusList.Clear();
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private async Task ChangeBookingPageAsync(int delta)
    {
        Search.PageNumber += delta;
        await RefreshBooking();
    }

    #region Date Selection
    private enum BookingDateShortcut
    {
        Today,
        Tomorrow,
        ThisWeek,
        ThisMonth
    }

    private async Task ApplyDateShortcutAsync(BookingDateShortcut shortcut)
    {
        var (from , to) = GetDateShortcutRange(shortcut , Search.TimeZoneInfo.LocalNow.Date);
        Search.FromDateTimeLocal = from.ToStartOfDay();
        Search.ToDateTimeLocal = to.ToEndOfDay();
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private bool IsDateShortcutActive(BookingDateShortcut shortcut)
    {
        var (from , to) = GetDateShortcutRange(shortcut , Search.TimeZoneInfo.LocalNow.Date);
        return Search.FromDateTimeLocal?.Date == from.Date && Search.ToDateTimeLocal?.Date == to.Date;
    }

    private static (DateTime From , DateTime To) GetDateShortcutRange(BookingDateShortcut shortcut , DateTime today) => shortcut switch
    {
        BookingDateShortcut.Today => (today , today),
        BookingDateShortcut.Tomorrow => (today.AddDays(1) , today.AddDays(1)),
        BookingDateShortcut.ThisWeek => (today , today.AddDays((7 - (int)today.DayOfWeek) % 7)),
        BookingDateShortcut.ThisMonth => (today , new DateTime(today.Year , today.Month , DateTime.DaysInMonth(today.Year , today.Month))),
        _ => (today , today)
    };

    private static string GetDateShortcutLabel(BookingDateShortcut shortcut) => shortcut switch
    {
        BookingDateShortcut.ThisWeek => "This week",
        BookingDateShortcut.ThisMonth => "This month",
        _ => shortcut.ToString()
    };
    #endregion  Date Selection

    private async Task ToggleBookingStatus(BookingVO.BookingStatus status)
    {
        if (!Search.BookingStatusList.Remove(status))
        {
            Search.BookingStatusList.Add(status);
        }
        Search.PageNumber = 1;
        await RefreshBooking();
    }

    private static string GetBookingStatusLabel(BookingVO.BookingStatus status) => status switch
    {
        BookingVO.BookingStatus.Active => "Expected",
        BookingVO.BookingStatus.CheckedIn => "Checked in",
        _ => status.ToString()
    };

    private async Task ChangeBookingStatusAsync(BookingVO booking , BookingVO.BookingStatus status)
    {
        try
        {
            await _fdm.ChangeBookingStatus(booking , status).ShowProcessing(this);
            ShowMessage(
                $"{GetBookingStatusLabel(status)} status applied to {GetBookingReference(booking)}." ,
                "Booking status");
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private async Task RequestBookingStatusChangeAsync(BookingVO booking , BookingVO.BookingStatus status)
    {
        if (status != BookingVO.BookingStatus.Cancelled)
        {
            await ChangeBookingStatusAsync(booking , status);
            return;
        }

        var result = await _messageBox.ShowAsync(
            $"Cancel {GetBookingReference(booking)} for {booking.Customer?.Name ?? "this guest"}?",
            "Cancel Booking",
            MessageBox.MessageBoxType.Danger,
            MessageBox.MessageBoxButtonMode.CancelOK);

        if (result is MessageBox.MessageBoxResult.OK or MessageBox.MessageBoxResult.Yes)
            await ChangeBookingStatusAsync(booking , status);
    }

    private async Task RequestSelectedBookingStatusAsync(BookingVO.BookingStatus status)
    {
        var selectedBookings = SelectedBookings;
        if (selectedBookings.Count == 0)
        {
            ShowWarning("Select at least one booking before applying a bulk status." , "Bulk booking status");
            return;
        }

        if (status == BookingVO.BookingStatus.Cancelled)
        {
            var result = await _messageBox.ShowAsync(
                $"Cancel {selectedBookings.Count} selected booking{(selectedBookings.Count == 1 ? string.Empty : "s")}?",
                "Cancel Selected Bookings",
                MessageBox.MessageBoxType.Danger,
                MessageBox.MessageBoxButtonMode.CancelOK);

            if (result is not (MessageBox.MessageBoxResult.OK or MessageBox.MessageBoxResult.Yes))
                return;
        }

        await ChangeSelectedBookingStatusAsync(status);
    }

    private async Task ChangeSelectedBookingStatusAsync(BookingVO.BookingStatus status)
    {
        var selectedBookings = SelectedBookings;
        if (selectedBookings.Count == 0)
        {
            ShowWarning("Select at least one booking before applying a bulk status." , "Bulk booking status");
            return;
        }

        try
        {
            var result = await _fdm
                .ChangeBookingStatuses(selectedBookings.ToList() , status)
                .ShowProcessing(this);

            if (result.FailureCount == 0)
            {
                ShowMessage(
                    $"{result.SuccessCount} booking{(result.SuccessCount == 1 ? string.Empty : "s")} updated to {GetBookingStatusLabel(status)}." ,
                    "Bulk booking status");
            }
            else
            {
                ShowWarning(
                    $"{result.SuccessCount} updated; {result.FailureCount} could not be changed.{(result.Errors.Count > 0 ? $" {result.Errors[0]}" : string.Empty)}" ,
                    "Bulk booking status");
            }

            _selectedBookingIds.Clear();
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private bool CanApplySelectedStatus(BookingVO.BookingStatus status)
    {
        var selectedBookings = SelectedBookings;
        return selectedBookings.Count > 0
            && selectedBookings.All(booking => _fdm.CanChangeBookingStatus(booking , status));
    }

    private async Task RefreshBooking()
    {
        try
        {
            _searchVersion++;
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    #endregion Booking Management

    #region Arrival

    private void OpenArrivalDialog(ArrivalVO arrival)
    {
        _selectedArrival = arrival;
        _isArrivalDialogOpen = true;
    }

    private void HandleArrivalKeyDown(KeyboardEventArgs args , ArrivalVO arrival)
    {
        if (args.Key is "Enter" or " ")
        {
            OpenArrivalDialog(arrival);
        }
    }

    private void OnArrivalDialogOpenChanged(bool isOpen)
    {
        _isArrivalDialogOpen = isOpen;
    }

    private async Task OnArrivalStatusChanged((ArrivalVO Arrival , ArrivalStatus Status) change)
    {
        try
        {
            await _fdm.ChangeStatus(change.Arrival , change.Status);
            _isArrivalDialogOpen = false;
            ShowMessage(
                $"Arrival changed to {change.Status}." ,
                "Arrival status");
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }
    #endregion Arriva

    private void ToggleBookingSelection(Guid bookingId , ChangeEventArgs args)
    {
        var isSelected = args.Value is bool value
            ? value
            : bool.TryParse(args.Value?.ToString() , out var parsed) && parsed;

        if (isSelected)
            _selectedBookingIds.Add(bookingId);
        else
            _selectedBookingIds.Remove(bookingId);
    }

    private void ToggleAllVisibleBookings(ChangeEventArgs args)
    {
        var isSelected = args.Value is bool value
            ? value
            : bool.TryParse(args.Value?.ToString() , out var parsed) && parsed;

        if (isSelected)
        {
            foreach (var booking in BookingList)
                _selectedBookingIds.Add(booking.Id);
        }
        else
        {
            _selectedBookingIds.Clear();
        }
    }

    private void ClearBookingSelection()
        => _selectedBookingIds.Clear();

    private void OpenBookingDetail(BookingVO booking)
    {
        _selectedBooking = booking;
        _isBookingDetailOpen = true;
    }

    private void ShowBookingTable(BookingVO booking)
    {
        var tableId = booking.BookingTable?.Id;
        if (tableId is null)
        {
            ShowWarning("This booking has no assigned table.", "Floor status");
            return;
        }

        var floorIndex = FloorList.ToList().FindIndex(floor =>
            floor.TableList.Any(table => table.Id == tableId));
        if (floorIndex < 0)
        {
            ShowWarning("The assigned table is not on an available floor.", "Floor status");
            return;
        }

        _highlightedTableId = tableId;
        _selectedFloorIndex = floorIndex;
        _lowerView = OperationsView.Floor;
        _isBookingDetailOpen = false;
        _selectedBooking = null;
    }

    private void OnBookingDetailOpenChanged(bool isOpen)
    {
        _isBookingDetailOpen = isOpen;
        if (!isOpen)
            _selectedBooking = null;
    }

    private async Task OnBookingDetailStatusChanged((BookingVO Booking , BookingVO.BookingStatus Status) change)
    {
        await RequestBookingStatusChangeAsync(change.Booking , change.Status);
    }

    private void SetOperationsView(OperationsView view)
    {
        _lowerView = view;
    }

    private void ShowNextAttention()
    {
        var first = AttentionBookings.FirstOrDefault();
        if (first is not null)
            OpenBookingDetail(first);
    }

    private void CreateNewBooking()
    {
        if (Search.Resturant is null)
        {
            ShowWarning("Select a restaurant before creating a booking.", "New booking");
            return;
        }
        NavigationManager.NavigateToStaffBooking(Search.Resturant);
    }

    private async Task CompleteOrCheckInAsync(BookingVO booking)
    {
        var status = booking.Status == BookingVO.BookingStatus.CheckedIn
            ? BookingVO.BookingStatus.Completed
            : BookingVO.BookingStatus.CheckedIn;
        await ChangeBookingStatusAsync(booking , status);
    }

    public void Dispose()
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
    }

    private async Task ExportBookingsAsync()
    {
        if (BookingList.Count == 0)
        {
            ShowWarning("There are no bookings to export." , "Booking export");
            return;
        }

        var csv = BuildBookingCsv(BookingList);
        var fileName = $"brilliant-booking-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";

        await JS.InvokeVoidAsync("downloadOwnerBookingsCsv" , fileName , csv);
        ShowMessage($"{BookingList.Count} booking{(BookingList.Count == 1 ? string.Empty : "s")} exported." , "Booking export");
    }

    public static string BuildBookingCsv(IList<BookingVO> bookings)
    {
        ArgumentNullException.ThrowIfNull(bookings);

        var csv = new StringBuilder();
        csv.AppendLine("Reference,Guest,Phone,Email,Date,From,To,Party,Table,Occasion,Status,Notes");

        foreach (var booking in bookings)
        {
            var values = new[]
            {
                booking.Reference ,
                booking.Customer?.Name ?? string.Empty ,
                booking.Customer?.Phone ?? string.Empty ,
                booking.Customer?.Email ?? string.Empty ,
                booking.FromDateTimeLocal.ToString("yyyy-MM-dd" , CultureInfo.InvariantCulture) ,
                booking.FromDateTimeLocal.ToString("HH:mm" , CultureInfo.InvariantCulture) ,
                booking.ToDateTimeLocal.ToString("HH:mm" , CultureInfo.InvariantCulture) ,
                booking.GuestCount.ToString(CultureInfo.InvariantCulture) ,
                booking.BookingTable?.Name ?? string.Empty ,
                booking.Occasion ,
                GetBookingStatusLabel(booking.Status) ,
                booking.Note
            };

            csv.AppendLine(string.Join("," , values.Select(EscapeCsv)));
        }

        return csv.ToString();
    }

    private static string EscapeCsv(string? value)
    {
        var safe = value ?? string.Empty;
        if (safe.IndexOfAny(['"', ',', '\r', '\n']) >= 0)
            return $"\"{safe.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        return safe;
    }

    private static string GetBookingReference(BookingVO booking)
        => string.IsNullOrWhiteSpace(booking.Reference)
            ? booking.Id.ToString()
            : booking.Reference;

    private async Task RefreshOperationsAsync()
    {
        try
        {
            var venues = await _fdm.GetOperationsVenuesAsync();
            if (venues.Count > 0)
            {
                ResturantList = venues;

                if (Search.Resturant is null
                    || ResturantList.All(venue => venue.Id != Search.Resturant.Id))
                {
                    Search.Resturant = ResturantList.First();
                    _selectedVenueIndex = 0;
                }
                else
                {
                    _selectedVenueIndex = ResturantList
                        .Select((venue , index) => (venue , index))
                        .First(item => item.venue.Id == Search.Resturant.Id).index;
                }
            }

            await dgSearch();
            ShowMessage("Live operations refreshed." , "Operations");
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private int GetTableX(int tableIndex) => 120 + tableIndex % 4 * 180;

    private int GetTableY(int tableIndex) => 110 + tableIndex / 4 * 100;

    private int GetFloorPlanHeight()
        => Math.Max(450 , (TableList.Count + 3) / 4 * 100 + 90);

    private int GetFloorBoundaryHeight() => GetFloorPlanHeight() - 40;

    private static string GetTableClass(TableVO table)
        => table.Status switch
        {
            TableVO.TableStatus.Available => "available",
            TableVO.TableStatus.Reserved => "reserved",
            TableVO.TableStatus.Seated => "seated",
            TableVO.TableStatus.Selected => "selected",
            _ => "available"
        };

    private static string GetTableStatus(TableVO table)
        => table.Status switch
        {
            TableVO.TableStatus.Available => "AVAILABLE",
            TableVO.TableStatus.Reserved => "RESERVED",
            TableVO.TableStatus.Seated => "SEATED",
            TableVO.TableStatus.Selected => "SELECTED",
            _ => "AVAILABLE"
        };

    private static string GetTableLabel(TableVO table)
        => $"{table.Name}, {GetTableStatus(table)}, capacity {table.Capacity}";

    private static string GetArrivalClass(ArrivalVO arrival)
        => arrival.Status == ArrivalStatus.Seated ? "arrival-seated" : "arrival-upcoming";

    private static string GetArrivalStatusClass(ArrivalVO arrival)
        => arrival.Status == ArrivalStatus.Seated ? "seated" : "upcoming";

    private static string GetTimeLeft(TimeSpan fromTime)
    {
        var remaining = fromTime - DateTime.Now.TimeOfDay;
        if (remaining <= TimeSpan.Zero)
        {
            return "now";
        }

        return remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}h {remaining.Minutes}m left"
            : $"{remaining.Minutes}m left";
    }

    private static string GetTimeLeft(BookingVO booking)
    {
        var remaining = booking.FromDateTimeUTC - DateTime.UtcNow;

        if (remaining <= TimeSpan.Zero)
            return "Started";

        return remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}h {remaining.Minutes:00}m left"
            : $"{(int)remaining.TotalMinutes} min left";

        /*var remaining = booking.FromDateTimeUTC - DateTime.UtcNow;
        var start = booking.FromDateTimeLocal.ToString(@"hh\:mm");

        if (remaining <= TimeSpan.Zero)
            return $"Started {start}";

        var countdown = remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}h {remaining.Minutes:00}m"
            : $"{(int)remaining.TotalMinutes} min";

        return $"Starts {start} (in {countdown})";*/
    }
}