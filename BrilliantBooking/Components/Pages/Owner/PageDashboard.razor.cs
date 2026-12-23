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
    [Inject] private IDashboardFDM _fdm { get; set; } = default!;
    [Inject] private IMessageBoxService _messageBox { get; set; } = default!;
    //private readonly DashboardSH Search = new();
    private readonly BookingSH Search = new() { Route = MenuVO.NavigationRoutes.Dashboard , BookingStatusList = DefaultStatus };

    private IList<RestaurantVO> ResturantList = new List<RestaurantVO>();
    private IList<BookingVO> BookingList = new List<BookingVO>();
    private IList<ArrivalVO> ArrivalList = new List<ArrivalVO>();

    private int _selectedVenueIndex;
    private int _selectedFloorIndex;
    private ArrivalVO? _selectedArrival;
    private bool _isArrivalDialogOpen;
    private BookingVO? _selectedBooking;
    private bool _isBookingDetailOpen;
    private TableVO? _selectedTable;
    private readonly HashSet<Guid> _selectedBookingIds = new();
    private OperationsView _lowerView = OperationsView.Floor;
    private CancellationTokenSource? _searchDebounceCts;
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

    private int ActiveTableCount => TableList.Count(table => table.Status != TableVO.TableStatus.Available);
    private int ReservedTableCount => TableList.Count(table => table.Status == TableVO.TableStatus.Reserved);
    private string NextArrivalTime => ArrivalList is not { Count: > 0 } ? "--:--" : ArrivalList.Min(arrival => arrival.Time).ToString(@"hh\:mm");
    private IReadOnlyList<BookingVO> AttentionBookings =>
        BookingSummary.PendingConfirmation
            .Concat(BookingSummary.NextTwoHours.Where(booking =>
                booking.Status == BookingVO.BookingStatus.Active
                && booking.ToDateTimeUTC > DateTime.UtcNow))
            .DistinctBy(booking => booking.Id)
            .Take(5)
            .ToList();
    private string AttentionSummary => AttentionBookings.Count switch
    {
        0 => "No immediate booking exceptions",
        1 => "1 booking needs review",
        _ => $"{AttentionBookings.Count} bookings need review"
    };

    private string ActiveFilterSummary
    {
        get
        {
            var filters = new List<string>();
            if (!string.IsNullOrWhiteSpace(Search.Text))
                filters.Add($"Search: {Search.Text.Trim()}");
            if (Search.FromDateTimeLocal.HasValue)
                filters.Add(Search.FromDateTimeLocal.Value.Date == DateTime.Today
                    ? "Today"
                    : Search.FromDateTimeLocal.Value.ToString("dd MMM yyyy"));
            if (Search.ToDateTimeLocal.HasValue)
                filters.Add($"Through {Search.ToDateTimeLocal.Value:dd MMM yyyy}");
            if (Search.BookingStatusList.Count > 0)
                filters.Add(string.Join(", ", Search.BookingStatusList.Select(GetBookingStatusLabel)));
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
        await Task.Run(async () =>
        {
            FloorList = (await _fdm.GetFloorListBy(Search.Resturant))
                .Where(x => x.TableList is { Count: > 0 })
                .ToList();
            Search.TimeZoneInfo = TimeZoneInfo;
            BookingList = await _fdm.GetBookingList(Search);
            ArrivalList = await _fdm.GetArrivalList(Search.Resturant);
            BookingSummary = await _fdm.GetBookingSummary(BookingList , Search);

            
            _= _fdm.ProcessSite();

        }).ShowProcessing(this);

        _selectedFloorIndex = 0;
        _selectedBookingIds.RemoveWhere(id => BookingList.All(booking => booking.Id != id));
        if (_selectedBooking is not null
            && BookingList.All(booking => booking.Id != _selectedBooking.Id))
        {
            _isBookingDetailOpen = false;
            _selectedBooking = null;
        }
        ApplyActiveBookingReservations(DateTime.Now);
    }

    private void ApplyActiveBookingReservations(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var currentTime = now.TimeOfDay;
        var activeTableIds = new HashSet<Guid>();
        var seatedTableIds = new HashSet<Guid>();

        foreach (var booking in BookingList)
        {
            if (booking.BookingTable is null)
                continue;

            var bookingDate = booking.Date != default
                ? booking.Date
                : booking.FromDateTimeUTC == default
                    ? today
                    : DateOnly.FromDateTime(booking.FromDateTimeUTC);

            var fromTime = booking.FromTime != default
                ? booking.FromTime
                : booking.FromDateTimeUTC == default
                    ? TimeSpan.Zero
                    : booking.FromDateTimeUTC.TimeOfDay;

            var toTime = booking.ToTime != default
                ? booking.ToTime
                : booking.ToDateTimeUTC == default
                    ? fromTime
                    : booking.ToDateTimeUTC.TimeOfDay;

            var isInsideWindow = bookingDate == today
                && fromTime <= currentTime
                && currentTime < toTime;

            if (!isInsideWindow)
                continue;

            if (booking.Status == BookingVO.BookingStatus.CheckedIn)
                seatedTableIds.Add(booking.BookingTable.Id);
            else if (booking.Status == BookingVO.BookingStatus.Active)
                activeTableIds.Add(booking.BookingTable.Id);
        }

        foreach (var table in FloorList.SelectMany(floor => floor.TableList))
        {
            if (seatedTableIds.Contains(table.Id))
                table.Status = TableVO.TableStatus.Seated;
            else if (activeTableIds.Contains(table.Id))
                table.Status = TableVO.TableStatus.Reserved;
        }
    }

    private async Task beginEdit()
    {
        Search.FromDateTimeLocal = TimeZoneInfo.LocalNow.Date;
        Search.ToDateTimeLocal = Search.ToDateTimeLocal.ToEndOfDay();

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
        _searchDebounceCts = new CancellationTokenSource();

        Search.Text = args.Value?.ToString() ?? string.Empty;
        _isSearching = true;
        StateHasChanged();

        try
        {
            await Task.Delay(350, _searchDebounceCts.Token);
            await RefreshBooking();
        }
        catch (TaskCanceledException)
        {
            return;
        }
        finally
        {
            if (!_searchDebounceCts.IsCancellationRequested)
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
        await RefreshBooking();
    }

    private async Task OnFromDateChanged(ChangeEventArgs args)
    {
        Search.FromDateTimeLocal = args.Value.ParseDateTimeOrNull();
        await RefreshBooking();
    }

    private async Task OnToDateChanged(ChangeEventArgs args)
    {
        Search.ToDateTimeLocal = args.Value.ParseDateTimeOrNull();
        await RefreshBooking();
    }

    private async Task ResetBookingFiltersAsync()
    {
        _searchDebounceCts?.Cancel();
        Search.Text = string.Empty;
        Search.FromDateTimeLocal = DateOnly.Date.ToDateTime(TimeOnly.MinValue);
        Search.ToDateTimeLocal = null;
        Search.BookingStatusList = DefaultStatus;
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

    private void OnBookingDetailOpenChanged(bool isOpen)
    {
        _isBookingDetailOpen = isOpen;
        if (!isOpen)
            _selectedBooking = null;
    }

    private async Task OnBookingDetailStatusChanged((BookingVO Booking , BookingVO.BookingStatus Status) change)
    {
        await RequestBookingStatusChangeAsync(change.Booking , change.Status);
        _isBookingDetailOpen = false;
        _selectedBooking = null;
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
        NavigationManager.NavigateToBooking(restaurant: Search.Resturant);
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

    private void ToggleTableStatus(TableVO table)
    {
        _selectedTable = table;
    }

    private void HandleTableKeyDown(KeyboardEventArgs args , TableVO table)
    {
        if (args.Key is "Enter" or " ")
        {
            ToggleTableStatus(table);
        }
    }

    private async Task ChangeTableStatusAsync(TableVO.TableStatus status)
    {
        if (_selectedTable is null)
            return;

        try
        {
            await _fdm.ChangeTableStatus(_selectedTable , status).ShowProcessing(this);
            _selectedTable.Status = status;
            ShowMessage(
                $"{_selectedTable.Name} changed to {GetTableStatus(_selectedTable)}." ,
                "Table status");
            await dgSearch();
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

    private static string GetTableStatusLabel(TableVO.TableStatus status)
        => status switch
        {
            TableVO.TableStatus.Available => "Available",
            TableVO.TableStatus.Reserved => "Reserved",
            TableVO.TableStatus.Seated => "Seated",
            TableVO.TableStatus.Selected => "Selected",
            _ => "Available"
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