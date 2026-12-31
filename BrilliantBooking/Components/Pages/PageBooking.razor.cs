using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.Managers;
using Data.Services;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using System.Globalization;
using static BrilliantBooking.Components.Pages.HomeBase;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.Booking)]
[RouteAccess]
public partial class PageBooking
{
    private BookingVO Booking = new() { Customer = new CustomerVO() };
    private BookingFDM _fdm = new();
    private bool _isSubmitting;
    private bool _isUpdatingAvailability;
    private bool _availabilityReady;
    private bool _availabilityError;
    private bool _isLoadingBooking = true;
    private bool _floorPlanExpanded;
    private bool _staffModeRequested;
    private Guid? _staffUserId;
    private Guid? _staffOwnerId;
    private Guid? _staffRestaurantId;
    private bool _staffAccessDenied;
    private IReadOnlyList<DiningTimeSlot> _diningTimeSlots = Array.Empty<DiningTimeSlot>();

    // Presentation-only: number of days shown in the mobile quick-date strip.
    public const int DateStripDayCount = 7;

    // Presentation-only: mobile restaurant card image source, reusing the same
    // photo endpoint / ImageUrl fallback convention as the explore page.
    protected string? RestaurantImageSrc
    {
        get
        {
            var restaurant = Booking.Restaurant;
            if (restaurant is null)
                return null;

            var photo = restaurant.PhotoList?.FirstOrDefault(p => p.Id != Guid.Empty);
            if (photo is not null)
                return $"/api/restaurants/photos/{photo.Id}";

            return string.IsNullOrWhiteSpace(restaurant.ImageUrl) ? null : restaurant.ImageUrl;
        }
    }

    private void ToggleFloorPlan() => _floorPlanExpanded = !_floorPlanExpanded;

    // Presentation-only: sequential day strip (today + n days) in the restaurant
    // timezone. Unlike GetShortcutDate(2) ("This Friday"), the strip stays in
    // chronological order; selection still flows through OnFromDateChanged.
    private DateTime GetStripDate(int offset) => GetShortcutDate(0).AddDays(offset);

    private async Task SelectDateStripDay(int offset)
    {
        DateTime stripDate = GetStripDate(offset);
        await OnFromDateChanged(stripDate.Date + Booking.FromDateTimeLocal.TimeOfDay);
    }

    public sealed record DiningTimeSlot(
        TimeOnly Start ,
        DateTime End ,
        TimeSpan Duration ,
        bool IsAvailable ,
        string Reason);

    public IReadOnlyList<DiningTimeSlot> DiningTimeSlots => _diningTimeSlots;

    #region SupplyParameterFromQuery
    private Guid? _restaurantId;
    [SupplyParameterFromQuery]
    public string? qR { set => value.ValidateQueryGuidParameter(NavigationManager , "Restaurant" , guid => _restaurantId = guid); }
    private Guid? _reBookingId;
    [SupplyParameterFromQuery]
    public string? qRB { set => value.ValidateQueryGuidParameter(NavigationManager , "Rebooking" , guid => _reBookingId = guid); }
    private DateOnly? _requestedDate;
    [SupplyParameterFromQuery]
    public string? qD
    {
        set
        {
            if (DateOnly.TryParseExact(value , "yyyy-MM-dd" , CultureInfo.InvariantCulture , DateTimeStyles.None , out var date))
                _requestedDate = date;
        }
    }
    private TimeOnly? _requestedTime;
    [SupplyParameterFromQuery]
    public string? qT
    {
        set
        {
            if (TimeOnly.TryParseExact(value , "HH:mm" , CultureInfo.InvariantCulture , DateTimeStyles.None , out var time))
                _requestedTime = time;
        }
    }
    private int? _requestedPartySize;
    [SupplyParameterFromQuery]
    public string? qP
    {
        set
        {
            if (int.TryParse(value , out int partySize) && partySize is >= 1 and <= 8)
                _requestedPartySize = partySize;
        }
    }
    private bool _editRequested;
    [SupplyParameterFromQuery(Name = "qE")]
    public string? qE
    {
        set
        {
            _editRequested = string.Equals(value, "1", StringComparison.Ordinal);
        }
    }

    [SupplyParameterFromQuery(Name = "qStaff")]
    public string? qStaff
    {
        set => _staffModeRequested = string.Equals(value, "1", StringComparison.Ordinal);
    }

    #endregion


    public IReadOnlyList<(int Offset , string Label)> DateShortcuts { get; } = new[]
    {
        (0, "Today"), (1, "Tomorrow"), (2, "This Friday")
    };
    public IReadOnlyList<string> Occasions { get; } = new[]
    {
        "🎂 Birthday", "🥂 Anniversary", "💼 Business Meal", "❤️ Date Night"
    };
    public IReadOnlyList<string> DietaryOptions { get; } = new[]
    {
        "🌱 Vegan / Plant", "🌾 Gluten-Free", "🌙 Halal", "🥜 Nut Allergy", "🥛 Dairy Free"
    };

    private bool HasAvailableWindow => _availabilityReady && _diningTimeSlots.Any(slot =>
        slot.IsAvailable && slot.Start == TimeOnly.FromDateTime(Booking.FromDateTimeLocal));
    private bool ControlsDisabled => _isLoadingBooking || _isUpdatingAvailability || _isSubmitting;
    private bool IsStaffMode
    {
        get
        {
            var user = UserSessionManager.CurrentUserIfExists;
            return _staffModeRequested && IsNew && !_reBookingId.HasValue
                && _restaurantId.HasValue && _restaurantId == _staffRestaurantId
                && UserSessionManager.IskeyExist && user?.Type == UserVO.UserType.Owner
                && user.Id == _staffUserId && user.Owner?.Id == _staffOwnerId;
        }
    }
    private int CurrentProgress => Booking.BookingConfirmed || Booking.BookingTable is not null ? 3 : HasAvailableWindow ? 2 : 1;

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
                await beginEdit();
            }
            catch (Exception ex)
            {
                ShowException(ex);
            }
            finally
            {
                _isLoadingBooking = false;
                if (_staffModeRequested && !IsStaffMode)
                    _staffAccessDenied = true;
                StateHasChanged();
            }
        }
    }

    private async Task beginEdit()
    {
        if (_staffModeRequested)
        {
            if (!await VerifyStaffAccessAsync())
            {
                _staffAccessDenied = true;
                return;
            }
        }

        if (GetEntityId() is Guid id && id != Guid.Empty)
        {
            Booking = await _fdm.GetBookingBy(id).ShowProcessing(this);
            if (_editRequested)
            {
                Booking.BookingConfirmed = false;
            }
        }
        else
        {
            if(_reBookingId.HasValue)
            {
                Booking = await _fdm.ReBook(_reBookingId.Value).ShowProcessing(this);
                ApplyNextThirtyMinuteDefault();
            }
            else if (_restaurantId.HasValue)
            {
                Booking = await _fdm.GetNew(_restaurantId.Value).ShowProcessing(this);
                if (IsStaffMode)
                    Booking.Customer = new CustomerVO();
                ApplyNextThirtyMinuteDefault();
            }
        }

        Booking.TimeZoneInfo = TimeZoneInfo;

        if (!Booking.BookingConfirmed)
        {
            if (_requestedPartySize.HasValue)
            {
                Booking.GuestCount = _requestedPartySize.Value;
            }

            if (_requestedDate.HasValue && _requestedTime.HasValue)
            {
                DateTime requestedStart = _requestedDate.Value.ToDateTime(_requestedTime.Value);
                if (requestedStart >= DateTime.Today)
                {
                    SetBookingWindow(requestedStart, TimeSpan.FromHours(1));
                }
            }
        }
        if (!Booking.BookingConfirmed)
        {
            await RunAvailabilityUpdateAsync(async () =>
            {
                await RefreshDiningTimeSlotsAsync();
                await CheckAvilableTables();
            });
        }
        StateHasChanged();
    }

    private async Task<bool> VerifyStaffAccessAsync()
    {
        _staffUserId = null;
        _staffOwnerId = null;
        _staffRestaurantId = null;
        var user = UserSessionManager.CurrentUserIfExists;
        if (!IsNew || _reBookingId.HasValue || !_restaurantId.HasValue
            || _restaurantId == Guid.Empty || !UserSessionManager.IskeyExist
            || user?.Type != UserVO.UserType.Owner || user.Id == Guid.Empty
            || user.Owner is null || user.Owner.Id == Guid.Empty)
            return false;

        Guid userId = user.Id;
        Guid ownerId = user.Owner.Id;
        Guid restaurantId = _restaurantId.Value;
        var venues = await new DashboardFDM().GetResturantList();
        user = UserSessionManager.CurrentUserIfExists;
        if (!_staffModeRequested || !IsNew || _reBookingId.HasValue
            || _restaurantId != restaurantId || !UserSessionManager.IskeyExist
            || user?.Type != UserVO.UserType.Owner || user.Id != userId
            || user.Owner?.Id != ownerId || !venues.Any(venue => venue.Id == restaurantId))
            return false;

        _staffUserId = userId;
        _staffOwnerId = ownerId;
        _staffRestaurantId = restaurantId;
        return true;
    }

    private async Task RunAvailabilityUpdateAsync(Func<Task> update)
    {
        if (_isUpdatingAvailability || _isSubmitting)
            return;

        _isUpdatingAvailability = true;
        _availabilityReady = false;
        _availabilityError = false;
        try
        {
            await update();
            _availabilityReady = true;
        }
        catch (Exception ex)
        {
            Booking.BookingTable = null;
            _availabilityError = true;
            ShowException(ex);
        }
        finally
        {
            _isUpdatingAvailability = false;
        }
    }

    private Task RetryAvailabilityAsync() => RunAvailabilityUpdateAsync(async () =>
    {
        await RefreshDiningTimeSlotsAsync();
        await CheckAvilableTables();
    });
    #region Date Time UTC/Local Handle
    private async Task OnFromDateChanged(DateTime selectedDate)
    {
        if (selectedDate.Date < GetShortcutDate(0).Date)
        {
            ShowWarning("Past dates cannot be used for a reservation.");
            return;
        }

        TimeSpan duration = GetSelectedDuration();
        SetBookingWindow(selectedDate, duration);
        Booking.BookingTable = null;
        await RefreshDiningTimeSlotsAsync();
        await CheckAvilableTables();
        StateHasChanged();
    }

    private async Task OnFromTimeChanged(ChangeEventArgs e)
    {
        if (!TimeOnly.TryParse(e.Value?.ToString() , CultureInfo.InvariantCulture , DateTimeStyles.None , out var from))
            return;

        TimeOnly rounded = RoundTimeOnlyToThirtyMinutes(from);
        DateTime selected = rounded == TimeOnly.MinValue
            ? Booking.FromDateTimeLocal.Date.AddDays(1)
            : Booking.FromDateTimeLocal.Date + rounded.ToTimeSpan();
        TimeSpan duration = GetSelectedDuration();
        SetBookingWindow(selected, duration);
        Booking.BookingTable = null;
        await RefreshDiningTimeSlotsAsync(false);
        await CheckAvilableTables();
        StateHasChanged();
    }

    private async Task OnToTimeChanged(ChangeEventArgs e)
    {
        if (!TimeOnly.TryParse(e.Value?.ToString() , CultureInfo.InvariantCulture , DateTimeStyles.None , out var to))
            return;

        DateTime start = Booking.FromDateTimeLocal;
        DateTime end = start.Date + to.ToTimeSpan();

        if (to <= TimeOnly.FromDateTime(start))
        {
            ShowWarning("The end time must be after the start time. Cross-midnight reservations are not accepted.");
            StateHasChanged();
            return;
        }

        if (end <= start)
        {
            ShowWarning("The end time must be after the start time.");
            StateHasChanged();
            return;
        }

        Booking.SetToDateTimeLocalAndEnsureAfterFrom(end);
        Booking.BookingTable = null;
        await RefreshDiningTimeSlotsAsync(false);
        await CheckAvilableTables();
        StateHasChanged();
    }

    private async Task OnMobileDateChanged(ChangeEventArgs e)
    {
        if (!DateOnly.TryParseExact(
                e.Value?.ToString(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
        {
            return;
        }

        TimeSpan time = Booking.FromDateTimeLocal.TimeOfDay;
        await OnFromDateChanged(date.ToDateTime(TimeOnly.FromTimeSpan(time)));
    }
    #endregion Time UTC/Local Handle


    private async Task GoToBookingStep(int step)
    {
        try
        {
            await _fdm.ValidateTap(step - 1 , Booking);
            if (step > 2 && Booking.BookingTable is null)
            {
                ShowWarning("Please select a table before continuing.");
                return;
            }

            if (step == 2)
            {
                await RefreshDiningTimeSlotsAsync();
                TimeOnly selectedStart = TimeOnly.FromDateTime(Booking.FromDateTimeLocal);
                if (!_diningTimeSlots.Any(slot =>
                        slot.IsAvailable && slot.Start == selectedStart))
                {
                    ShowWarning("The selected time is no longer available. Please choose another time.");
                    return;
                }
            }

            bool enteringTableSelection = Booking.Step != 2 && step == 2;
            Booking.Step = step;

            if (enteringTableSelection)
            {
                await RefreshDiningTimeSlotsAsync();
                await CheckAvilableTables();
            }
        }
        catch(Exception ex)
        {
            ShowException(ex);
        }
    }

    private async Task SelectDateShortcut(int offset)
    {
        DateTime shortcut = GetShortcutDate(offset);
        await OnFromDateChanged(shortcut.Date + Booking.FromDateTimeLocal.TimeOfDay);
    }

    //private void OnDateChanged(ChangeEventArgs e)
    //{
    //    if (DateOnly.TryParseExact(e.Value?.ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
    //    {
    //        Booking.Date = date;
    //    }
    //}

    private DateTime GetShortcutDate(int offset)
    {
        DateTime today = TimeZoneInfo is not null
            ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo)
            : DateTime.Now;

        return offset switch
        {
            0 => today.Date,
            1 => today.Date.AddDays(1),
            2 => today.Date.AddDays(((int)DayOfWeek.Friday - (int)today.DayOfWeek + 7) % 7),
            _ => today.Date.AddDays(offset)
        };
    }

    private bool IsDateShortcutSelected(int offset) =>
        Booking.FromDateTimeLocal.Date == GetShortcutDate(offset).Date;

    public static DateTime RoundToNextThirtyMinute(DateTime localNow)
    {
        long minuteIndex = (long)Math.Ceiling(localNow.TimeOfDay.TotalMinutes / 30d);
        long totalMinutes = minuteIndex * 30;
        if (totalMinutes >= 24 * 60)
        {
            return localNow.Date.AddDays(1);
        }

        return localNow.Date.AddMinutes(totalMinutes);
    }

    private static TimeOnly RoundTimeOnlyToThirtyMinutes(TimeOnly time)
    {
        int totalMinutes = time.Hour * 60 + time.Minute;
        int rounded = (int)(Math.Ceiling(totalMinutes / 30d) * 30);
        if (rounded >= 24 * 60)
            return TimeOnly.MinValue;

        return new TimeOnly(rounded / 60 , rounded % 60);
    }

    private void ApplyNextThirtyMinuteDefault()
    {
        Booking.TimeZoneInfo = TimeZoneInfo;
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow , TimeZoneInfo);
        DateTime rounded = RoundToNextThirtyMinute(localNow);
        Booking.SetFromDateTimeLocalWithOneHourDuration(rounded);
        Booking.BookingTable = null;
    }

    private TimeSpan GetSelectedDuration()
    {
        return GetBookingDuration(Booking);
    }

    private static TimeSpan GetBookingDuration(BookingVO booking)
    {
        TimeSpan duration = booking.ToDateTimeUTC - booking.FromDateTimeUTC;
        return duration > TimeSpan.Zero
            ? duration
            : TimeSpan.FromHours(1);
    }

    public static string FormatBookingDuration(BookingVO booking)
        => FormatDuration(GetBookingDuration(booking));

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration == TimeSpan.Zero)
            return "0 minutes";

        int totalMinutes = (int)Math.Round(duration.TotalMinutes);
        int hours = totalMinutes / 60;
        int minutes = totalMinutes % 60;

        if (hours > 0 && minutes > 0)
            return $"{hours} hr {minutes} min";
        if (hours > 0)
            return $"{hours} {(hours == 1 ? "hour" : "hours")}";
        return $"{minutes} minutes";
    }

    private void SetBookingWindow(DateTime startLocal, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            duration = TimeSpan.FromHours(1);

        Booking.SetFromDateTimeLocalWithDuration(startLocal , duration);
    }

    private async Task SubmitGuestDetails()
    {
        await GoToBookingStep(3);
    }
    public void ToggleOccasion(string occasion) => Booking.Occasion = Booking.Occasion == occasion ? "" : occasion;
    public void ToggleDietary(string item)
    {
        if (!Booking.Dietary.Add(item)) Booking.Dietary.Remove(item);
    }

    public async Task SelectPartySize(int guests)
    {
        if (guests < 1)
            return;

        Booking.GuestCount = guests;
        if (Booking.BookingTable is not null
            && GetEffectiveCapacity(Booking.BookingTable) < guests)
        {
            Booking.BookingTable = null;
        }

        await RefreshDiningTimeSlotsAsync();
        await CheckAvilableTables();
        StateHasChanged();
    }

    public static int GetEffectiveCapacity(TableVO table)
        => table.GuestCount > 0
            ? table.GuestCount
            : table.Capacity;

    public (List<(TableVO Table, double X, double Y, double Width)> Layout, double CanvasHeight) BuildFloorLayout(IEnumerable<TableVO> tables)
    {
        var layout = new List<(TableVO Table, double X, double Y, double Width)>();
        double x = 30, y = 40, rowHeight = 0;
        foreach (var t in tables)
        {
            var s = Math.Max(t.GuestCount, 1);
            double w = 60 + s * 10;
            var h = s <= 2 ? 44 + s * 6 : 70;
            if (x + w > 770)
            {
                x = 30;
                y += rowHeight + 30;
                rowHeight = 0;
            }
            layout.Add((t, x + w / 2, y + h / 2, w));
            x += w + 10 + s * 4;
            rowHeight = Math.Max(rowHeight, h);
        }
        return (layout, Math.Max(450, y + rowHeight + 40));
    }

    public int SelectedFloorIndex { get; set; }

    protected IList<FloorVO> Floors => Booking.Restaurant?.FloorList ?? new List<FloorVO>();

    protected IList<TableVO> SelectedFloorTables =>
        Floors.Count == 0
            ? new List<TableVO>()
            : Floors[Math.Clamp(SelectedFloorIndex, 0, Floors.Count - 1)].TableList;

    protected void SelectFloor(int index)
    {
        if (index < 0 || index >= Floors.Count)
        {
            return;
        }

        SelectedFloorIndex = index;
    }

    protected bool CanSelectTable(TableVO table)
    {
        bool isSelected = Booking.BookingTable?.Id == table.Id;
        bool isSelectableStatus =
            table.Status == TableVO.TableStatus.Available ||
            (isSelected && table.Status == TableVO.TableStatus.Selected);

        return isSelectableStatus && GetEffectiveCapacity(table) >= Booking.GuestCount;
    }

    public static string StatusColor(TableVO.TableStatus status) => status switch
    {
        TableVO.TableStatus.Available => "#34C759",
        TableVO.TableStatus.Selected => "#0A84FF",
        TableVO.TableStatus.Reserved => "#FF9500",
        _ => "#9CA3AF"
    };

    public static string StatusLabel(TableVO.TableStatus status) => status switch
    {
        TableVO.TableStatus.Available => "Available",
        TableVO.TableStatus.Selected => "Selected",
        TableVO.TableStatus.Reserved => "Reserved",
        TableVO.TableStatus.Seated => "Seated",
        _ => "Unknown"
    };

    private async Task SelectTable(TableVO table)
    {
        if (!CanSelectTable(table))
        {
            if (table.Status != TableVO.TableStatus.Available)
                ShowWarning($"{table.Name} is not available. Please choose an available table from the floor plan.");
            int capacity = GetEffectiveCapacity(table);
            if (capacity < Booking.GuestCount)
                ShowWarning($"{table.Name} seats {capacity} guests, which is too small for your party of {Booking.GuestCount} guests. Please choose a larger table.");

            StateHasChanged();
            return;
        }

        Booking.BookingTable = table;
        await CheckAvilableTables();
        StateHasChanged();
    }

    private async Task OnTableKeyDown(KeyboardEventArgs e, TableVO table)
    {
        if (e.Key is "Enter" or " " )
        {
            await SelectTable(table);
        }
    }

    private async Task ConfirmBooking()
    {
        if (_staffModeRequested && !IsStaffMode)
        {
            ShowWarning("Staff access to this restaurant could not be verified.");
            return;
        }
        bool isStaffSubmission = IsStaffMode;

        if (_isSubmitting)
        {
            return;
        }

        if (_isUpdatingAvailability || _isLoadingBooking)
        {
            return;
        }

        if (Booking.BookingConfirmed)
        {
            return;
        }

        if (Booking.BookingTable is null)
        {
            ShowWarning("Please select a table before confirming.");
            return;
        }
        if (Booking.Customer is null)
        {
            ShowWarning("Please enter the guest details.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Booking.Customer.Name))
        {
            ShowWarning("Full name is required.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Booking.Customer.Phone))
        {
            ShowWarning("Mobile number is required.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Booking.Customer.Email)
            || !Booking.Customer.Email.Contains('@'))
        {
            ShowWarning("A valid email address is required.");
            return;
        }

        _isSubmitting = true;

        try
        {
            await _fdm.ValidateTap(1, Booking);
            _availabilityReady = false;
            await RefreshDiningTimeSlotsAsync(false);
            _availabilityReady = true;
            if (!HasAvailableWindow)
            {
                ShowWarning("The selected time is no longer available. Please choose another time.");
                return;
            }
            await CheckAvilableTables();
            if (Booking.BookingTable is null)
            {
                return;
            }

            if (_staffModeRequested != isStaffSubmission
                || (isStaffSubmission && (!IsStaffMode || Booking.Restaurant?.Id != _restaurantId
                    || !await VerifyStaffAccessAsync())))
            {
                _staffUserId = null;
                _staffOwnerId = null;
                _staffRestaurantId = null;
                _staffAccessDenied = true;
                ShowWarning("Staff access to this restaurant could not be verified.");
                return;
            }

            Booking = await _fdm.Persist(Booking).ShowProcessing(this);
            Booking.TimeZoneInfo = TimeZoneInfo;
            Booking.Step = 3;
            StateHasChanged();
        }
        catch(Exception ex)
        {
            if (_staffModeRequested && !IsStaffMode)
                _staffAccessDenied = true;
            if (!_availabilityReady)
            {
                Booking.BookingTable = null;
                _availabilityError = true;
            }
            ShowException(ex);
        }
        finally
        {
            _isSubmitting = false;
            StateHasChanged();
        }
    }

    private void ViewMyBookings()
    {
        NavigateTo(NavigationRoutes.Booking);
    }
    public void GoHome()
    {
        NavigationManager.NavigateTo(
            RouteUrlService.Url(NavigationRoutes.Explore),
            forceLoad: true);
    }
    public void EditBooking()
    {
        Booking.BookingConfirmed = false;
        StateHasChanged();
    }

    public async Task CancelConfirmedBookingAsync()
    {
        if (Booking.Id == Guid.Empty)
        {
            ShowWarning("This reservation cannot be cancelled because it has not been saved.");
            return;
        }

        try
        {
            await _fdm.ChangeBookingStatus(
                Booking,
                BookingVO.BookingStatus.Cancelled).ShowProcessing(this, "Cancelling reservation");
            ShowMessage(
                $"Reservation {Booking.ConfirmationCode} was cancelled.",
                "Reservation cancelled");
            if (IsCustomer)
                ViewMyBookings();
            else
                NavigationManager.NavigateTo(RouteUrlService.Url(NavigationRoutes.Explore), true);
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    public async Task DownloadCalendarAsync()
    {
        if (Booking.FromDateTimeUTC == default || Booking.ToDateTimeUTC == default)
            return;

        string escapeIcs(string value) => value
            .Replace("\\", "\\\\")
            .Replace(",", "\\,", StringComparison.Ordinal)
            .Replace(";", "\\;", StringComparison.Ordinal)
            .Replace("\r\n", "\\n", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);

        string formatUtc(DateTime value) =>
            value.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        string restaurantName = escapeIcs(Booking.Restaurant?.Name ?? "Restaurant");
        string title = escapeIcs($"Reservation at {Booking.Restaurant?.Name}");
        string location = escapeIcs(Booking.Restaurant?.Address ?? Booking.Restaurant?.Location ?? "");
        string description = escapeIcs(
            $"Booking reference: {Booking.ConfirmationCode}\\nGuests: {Booking.GuestCount}\\nTable: {Booking.BookingTable?.Name}");

        string ics = string.Join("\r\n",
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//BrilliantBooking//Reservation//EN",
            "BEGIN:VEVENT",
            $"UID:{Booking.ConfirmationCode}-{Booking.Id}@brilliantbooking",
            $"DTSTAMP:{formatUtc(DateTime.UtcNow)}",
            $"DTSTART:{formatUtc(Booking.FromDateTimeUTC)}",
            $"DTEND:{formatUtc(Booking.ToDateTimeUTC)}",
            $"SUMMARY:{title}",
            $"LOCATION:{location}",
            $"DESCRIPTION:{description}",
            "END:VEVENT",
            "END:VCALENDAR");

        await JS.InvokeVoidAsync(
            "downloadBookingCalendar",
            $"reservation-{Booking.ConfirmationCode.TrimStart('#').Replace('/', '-')}.ics",
            ics);
    }

    public static IReadOnlyList<DiningTimeSlot> BuildDiningTimeSlots(
        BookingVO booking ,
        IEnumerable<TimeSpan> availableStartTimes ,
        TimeZoneInfo zone ,
        DateTime utcNow ,
        TimeSpan? diningDuration = null)
    {
        if (booking?.Restaurant is null)
            return Array.Empty<DiningTimeSlot>();

        TimeSpan duration = diningDuration ?? GetBookingDuration(booking);

        DateTime localDate = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(booking.FromDateTimeUTC , DateTimeKind.Utc) ,
            zone).Date;

        if (booking.FromDateTimeUTC == default)
        {
            localDate = DateTime.UtcNow.Date;
        }

        RestaurantHourVO? openingHour = booking.Restaurant.OpeningHourList
            .FirstOrDefault(hour => hour.Day == localDate.DayOfWeek);

        if (openingHour?.IsClosed == true)
            return Array.Empty<DiningTimeSlot>();

        TimeSpan openingTime = openingHour?.OpenTime?.ToTimeSpan() ?? TimeSpan.FromHours(10);
        TimeSpan closingTime = openingHour?.CloseTime?.ToTimeSpan() ?? TimeSpan.FromHours(22);
        if (closingTime <= openingTime)
            return Array.Empty<DiningTimeSlot>();

        var available = availableStartTimes
            .Select(time => time)
            .ToHashSet();
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(utcNow , DateTimeKind.Utc) ,
            zone);
        var slots = new List<DiningTimeSlot>();

        for (TimeSpan start = openingTime ;
             start.Add(duration) <= closingTime ;
             start += TimeSpan.FromMinutes(30))
        {
            DateTime startLocal = localDate + start;
            DateTime endLocal = startLocal.Add(duration);

            if (startLocal <= localNow)
            {
                slots.Add(new DiningTimeSlot(
                    TimeOnly.FromTimeSpan(start) ,
                    endLocal ,
                    duration ,
                    false ,
                    "Past"));
            }
            else if (!available.Contains(start))
            {
                slots.Add(new DiningTimeSlot(
                    TimeOnly.FromTimeSpan(start) ,
                    endLocal ,
                    duration ,
                    false ,
                    "Unavailable"));
            }
            else
            {
                slots.Add(new DiningTimeSlot(
                    TimeOnly.FromTimeSpan(start) ,
                    endLocal ,
                    duration ,
                    true ,
                    "Available"));
            }
        }

        return slots;
    }

    private async Task RefreshDiningTimeSlotsAsync(bool autoSelectAvailable = true)
    {
        if (Booking.Restaurant is null)
            return;

        Booking.TimeZoneInfo = TimeZoneInfo;
        TimeSpan duration = GetSelectedDuration();
        IList<TimeSpan> available = await _fdm
            .GetAvailableStartTimes(Booking , Floors , duration)
            .ShowProcessing(this , "Checking availability" , "Loading open dining windows");

        _diningTimeSlots = BuildDiningTimeSlots(
            Booking ,
            available ,
            TimeZoneInfo ,
            DateTime.UtcNow ,
            duration);

        TimeOnly selected = TimeOnly.FromDateTime(Booking.FromDateTimeLocal);
        DiningTimeSlot? selectedSlot = _diningTimeSlots
            .FirstOrDefault(slot => slot.Start == selected);

        if (selectedSlot is null || !selectedSlot.IsAvailable)
        {
            if (!autoSelectAvailable)
            {
                ShowWarning("The selected dining window is no longer available.");
                Booking.BookingTable = null;
                StateHasChanged();
                return;
            }

            DiningTimeSlot? firstAvailable = _diningTimeSlots
                .FirstOrDefault(slot => slot.IsAvailable);
            if (firstAvailable is not null)
            {
                ApplyDiningTimeSlot(firstAvailable);
                Booking.BookingTable = null;
            }
            else
            {
                Booking.BookingTable = null;
            }
        }

        StateHasChanged();
    }

    private void ApplyDiningTimeSlot(DiningTimeSlot slot)
    {
        DateTime startLocal = Booking.FromDateTimeLocal.Date + slot.Start.ToTimeSpan();
        SetBookingWindow(startLocal , slot.Duration);
    }

    private async Task SelectDiningTimeSlot(DiningTimeSlot slot)
    {
        if (!slot.IsAvailable)
            return;

        ApplyDiningTimeSlot(slot);
        Booking.BookingTable = null;
        await CheckAvilableTables();
        StateHasChanged();
    }

    private async Task CheckAvilableTables()
    {
        if (Booking.Restaurant is null || Floors.Count == 0)
            return;

        TimeOnly selectedStart = TimeOnly.FromDateTime(Booking.FromDateTimeLocal);
        if (!_diningTimeSlots.Any(slot =>
                slot.IsAvailable && slot.Start == selectedStart))
        {
            Booking.BookingTable = null;
            return;
        }

        TableVO? previousTable = Booking.BookingTable;
        await _fdm.CheckAvilableTables(Booking , Floors).ShowProcessing(this);
        if (Booking.Id == Guid.Empty
            && previousTable is not null
            && Booking.BookingTable is null)
        {
            ShowWarning("Sorry, the table you selected is no longer available for your party size. Please choose a different table from the floor plan.");
        }

        if (Booking.BookingTable is not null)
        {
            for (int floorIndex = 0; floorIndex < Floors.Count; floorIndex++)
            {
                if (Floors[floorIndex].TableList.Any(table => table.Id == Booking.BookingTable.Id))
                {
                    SelectedFloorIndex = floorIndex;
                    break;
                }
            }
        }
    }
}