using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.VO.Booking;
using Data.VO.Operations;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using System.Globalization;
using static BrilliantBooking.Components.Pages.HomeBase;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.Booking)]
[RouteAccess]
public partial class PageBooking
{
    private BookingVO Booking = new();
    private BookingFDM _fdm = new();
    private bool _isSubmitting;

    #region SupplyParameterFromQuery
    private Guid? _restaurantId;
    [SupplyParameterFromQuery]
    public string? qR { set => value.ValidateQueryGuidParameter(NavigationManager , "Restaurant" , guid => _restaurantId = guid); }
    private Guid? _reBookingId;
    [SupplyParameterFromQuery]
    public string? qRB { set => value.ValidateQueryGuidParameter(NavigationManager , "Rebooking" , guid => _reBookingId = guid); }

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

    private string CurrentStepTitle => Booking.Step switch
    {
        1 => "Time & Guests",
        2 => "Select Table",
        3 => "Guest Details",
        _ => "Confirmation"
    };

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
        }
    }

    private async Task beginEdit()
    {
        if (GetEntityId() is Guid id && id != Guid.Empty)
        {
            Booking = await _fdm.GetBookingBy(id).ShowProcessing(this);
        }
        else
        {
            if(_reBookingId.HasValue)
            {
                Booking = await _fdm.ReBook(_reBookingId.Value).ShowProcessing(this);
                await CheckAvilableTables();
            }
            else if (_restaurantId.HasValue)
            {
                Booking = await _fdm.GetNew(_restaurantId.Value).ShowProcessing(this);
            }
        }
        Booking.TimeZoneInfo = TimeZoneInfo;
        StateHasChanged();
    }
    #region Date Time UTC/Local Handle
    private void OnFromDateChanged(DateTime selectedDate)
    {
        Booking.FromDateTimeLocal = selectedDate;

        Booking.ToDateTimeLocal = selectedDate.Date + Booking.ToDateTimeLocal.TimeOfDay;
        if (Booking.ToDateTimeLocal <= Booking.FromDateTimeLocal)
        {
            Booking.ToDateTimeLocal = Booking.FromDateTimeLocal.AddHours(1);
        }
    }

    private void OnFromTimeChanged(ChangeEventArgs e)
    {
        if (!TimeOnly.TryParseExact(e.Value?.ToString() , "HH:mm" , CultureInfo.InvariantCulture , DateTimeStyles.None , out var from))
            return;

        Booking.FromDateTimeLocal = Booking.FromDateTimeLocal.Date + from.ToTimeSpan();
        if (Booking.ToDateTimeLocal <= Booking.FromDateTimeLocal)
        {
            Booking.ToDateTimeLocal = Booking.FromDateTimeLocal.AddHours(1);
        }
    }

    private void OnToTimeChanged(ChangeEventArgs e)
    {
        if (!TimeOnly.TryParseExact(e.Value?.ToString() , "HH:mm" , CultureInfo.InvariantCulture , DateTimeStyles.None , out var to))
            return;

        Booking.ToDateTimeLocal = Booking.ToDateTimeLocal.Date + to.ToTimeSpan();
        if (Booking.ToDateTimeLocal <= Booking.FromDateTimeLocal)
        {
            Booking.ToDateTimeLocal = Booking.FromDateTimeLocal.AddHours(1);
        }
    }

    private void OnMobileDateChanged(ChangeEventArgs e)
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
        OnFromDateChanged(date.ToDateTime(TimeOnly.FromTimeSpan(time)));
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

            bool enteringTableSelection = Booking.Step != 2 && step == 2;
            Booking.Step = step;

            if (enteringTableSelection)
            {
                await CheckAvilableTables();
            }
        }
        catch(Exception ex)
        {
            ShowException(ex);
        }
    }

    private void SelectDateShortcut(int offset)
    {
        DateTime shortcut = GetShortcutDate(offset);
        OnFromDateChanged(shortcut.Date + Booking.FromDateTimeLocal.TimeOfDay);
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

    private async Task SubmitGuestDetails()
    {
        await GoToBookingStep(4);
    }
    public void ToggleOccasion(string occasion) => Booking.Occasion = Booking.Occasion == occasion ? "" : occasion;
    public void ToggleDietary(string item)
    {
        if (!Booking.Dietary.Add(item)) Booking.Dietary.Remove(item);
    }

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

        return isSelectableStatus && table.GuestCount >= Booking.GuestCount;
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
        _ => "Unknown"
    };

    private void SelectTable(TableVO table)
    {
        if (!CanSelectTable(table))
        {
            if (table.Status != TableVO.TableStatus.Available)
                ShowWarning($"{table.Name} is not available. Please choose an available table from the floor plan.");
            if (table.GuestCount < Booking.GuestCount)
                ShowWarning($"{table.Name} seats {table.GuestCount} guests, which is too small for your party of {Booking.GuestCount} guests. Please choose a larger table.");

            StateHasChanged();
            return;
        }

        Booking.BookingTable = table;
        StateHasChanged();
    }

    private void OnTableKeyDown(KeyboardEventArgs e, TableVO table)
    {
        if (e.Key is "Enter" or " " )
        {
            SelectTable(table);
        }
    }

    private async Task ConfirmBooking()
    {
        if (_isSubmitting)
        {
            return;
        }

        if (Booking.BookingTable is null)
        {
            ShowWarning("Please select a table before confirming.");
            return;
        }

        _isSubmitting = true;

        try
        {
            await CheckAvilableTables();
            if (Booking.BookingTable is null)
            {
                return;
            }

            Booking = await _fdm.Persist(Booking).ShowProcessing(this);
            Booking.TimeZoneInfo = TimeZoneInfo;
            StateHasChanged();
        }
        catch(Exception ex)
        {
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


    private async Task CheckAvilableTables()
    {
        await _fdm.CheckAvilableTables(Booking , Floors).ShowProcessing(this);
        if(SelectedFloorTables is { Count: > 0})
        {
            if(Booking.Id == Guid.Empty)
            {
                if (Booking.BookingTable is null)
                    Booking.BookingTable = SelectedFloorTables.FirstOrDefault(x => x.Status == TableVO.TableStatus.Available && x.GuestCount >= Booking.GuestCount);
                else if(SelectedFloorTables.FirstOrDefault(x => x.Id == Booking.BookingTable.Id) is TableVO bookingTable
                   && (bookingTable.Status != TableVO.TableStatus.Available || bookingTable.GuestCount < Booking.GuestCount))
                {
                    ShowWarning("Sorry, the table you selected is no longer available for your party size. Please choose a different table from the floor plan.");
                    Booking.BookingTable = null;
                }


            }
        }
    }
}