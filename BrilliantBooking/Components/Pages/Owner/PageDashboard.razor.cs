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
using static Data.VO.MenuVO;
using static Data.VO.Operations.ArrivalVO;

namespace BrilliantBooking.Components.Pages.Owner;

[NavigationRoute(NavigationRoutes.Dashboard)]
[RouteAccess(UserVO.UserType.Owner)]
public partial class PageDashboard : PageBase
{
    private readonly DashboardFDM _fdm = new();
    //private readonly DashboardSH Search = new();
    private readonly BookingSH Search = new() { Route = MenuVO.NavigationRoutes.Dashboard, BookingStatusList = DefaultStatus};

    private IList<RestaurantVO> ResturantList = new List<RestaurantVO>();
    private IList<BookingVO> BookingList = new List<BookingVO>();
    private IList<ArrivalVO> ArrivalList = new List<ArrivalVO>();

    private int _selectedVenueIndex;
    private int _selectedFloorIndex;
    private ArrivalVO? _selectedArrival;
    private bool _isArrivalDialogOpen;

    private static IReadOnlyList<BookingVO.BookingStatus> BookingStatuses { get; } =
        Enum.GetValues<BookingVO.BookingStatus>();
    private static IList<BookingVO.BookingStatus> DefaultStatus => new List<BookingVO.BookingStatus>()
    {
            BookingVO.BookingStatus.Active,
            BookingVO.BookingStatus.Cancelled,
    };

    private IList<FloorVO> FloorList { get; set; } = new List<FloorVO>();
    private FloorVO? SelectedFloor => FloorList.Count > 0 && _selectedFloorIndex < FloorList.Count
        ? FloorList[_selectedFloorIndex]
        : null;
    private IList<TableVO> TableList => SelectedFloor?.TableList ?? new List<TableVO>();
    private IList<ArrivalVO> Arrivals { get; } = new List<ArrivalVO>();

    private BookingDashboardSummaryDTO BookingSummary { get; set; } = new();

    private int ActiveTableCount => TableList.Count(table => table.Status != TableVO.TableStatus.Available);
    private int ReservedTableCount => TableList.Count(table => table.Status == TableVO.TableStatus.Reserved);
    private string NextArrivalTime => Arrivals.Count == 0 ? "--:--" : Arrivals.Min(arrival => arrival.Time).ToString(@"hh\:mm");

    private int StatusPercentage(int count) =>
        BookingSummary.TotalBookings == 0 ? 0 : count * 100 / BookingSummary.TotalBookings;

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
            BookingSummary = await _fdm.GetBookingSummary(BookingList, Search);

        }).ShowProcessing(this);

        _selectedFloorIndex = 0;
        ApplyActiveBookingReservations(DateTime.Now);
    }

    private void ApplyActiveBookingReservations(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var currentTime = now.TimeOfDay;
        var activeTableIds = BookingList
            .Where(booking =>
                booking.Status == BookingVO.BookingStatus.Active &&
                booking.Date == today &&
                booking.FromTime <= currentTime &&
                currentTime < booking.ToTime &&
                booking.BookingTable is not null)
            .Select(booking => booking.BookingTable.Id)
            .ToHashSet();

        foreach (var table in FloorList.SelectMany(floor => floor.TableList))
        {
            if (activeTableIds.Contains(table.Id))
            {
                table.Status = TableVO.TableStatus.Reserved;
            }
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

        PopulateSampleArrivals();
    }

    private async Task OnVenueChanged(ChangeEventArgs args)
    {
        if (ResturantList is { Count: > 0 } && Guid.TryParse(args.Value?.ToString() , out Guid resturantId))
        {
            Search.Resturant = ResturantList.FirstOrDefault(x => x.Id == resturantId);            
            PopulateSampleArrivals();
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
        Search.Text = args.Value?.ToString() ?? string.Empty;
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
        var (from, to) = GetDateShortcutRange(shortcut, Search.TimeZoneInfo.LocalNow.Date);
        Search.FromDateTimeLocal = from.ToStartOfDay();
        Search.ToDateTimeLocal = to.ToEndOfDay();
        await RefreshBooking();
    }

    private bool IsDateShortcutActive(BookingDateShortcut shortcut)
    {
        var (from, to) = GetDateShortcutRange(shortcut, Search.TimeZoneInfo.LocalNow.Date);
        return Search.FromDateTimeLocal?.Date == from.Date && Search.ToDateTimeLocal?.Date == to.Date;
    }

    private static (DateTime From, DateTime To) GetDateShortcutRange(BookingDateShortcut shortcut, DateTime today) => shortcut switch
    {
        BookingDateShortcut.Today => (today, today),
        BookingDateShortcut.Tomorrow => (today.AddDays(1), today.AddDays(1)),
        BookingDateShortcut.ThisWeek => (today, today.AddDays((7 - (int)today.DayOfWeek) % 7)),
        BookingDateShortcut.ThisMonth => (today, new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),
        _ => (today, today)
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
        BookingVO.BookingStatus.CheckedIn => "Checked in",
        _ => status.ToString()
    };

    private async Task ChangeBookingStatusAsync(BookingVO booking, BookingVO.BookingStatus status)
    {
        try
        {
            await _fdm.ChangeBookingStatus(booking, status).ShowProcessing(this);
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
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

    private void HandleArrivalKeyDown(KeyboardEventArgs args, ArrivalVO arrival)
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

    private async Task OnArrivalStatusChanged((ArrivalVO Arrival, ArrivalStatus Status) change)
    {
        try
        {
            await _fdm.ChangeStatus(change.Arrival, change.Status);
            _isArrivalDialogOpen = false;
            await dgSearch();
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }
    #endregion Arriva
    private async Task RefreshOperationsAsync()
    {
        try
        {
            await dgSearch();
            var venues = await _fdm.GetOperationsVenuesAsync();
            if (venues.Count > 0)
            {
                //ResturantList = venues;
                _selectedVenueIndex = Math.Min(_selectedVenueIndex , ResturantList.Count - 1);
                PopulateSampleArrivals();
            }
        }
        catch (Exception ex)
        {
            ShowException(ex);
        }
    }

    private void ToggleTableStatus(TableVO table)
    {
        //table.Status = table.Status switch
        //{
        //    TableVO.TableStatus.Available => TableVO.TableStatus.Selected,
        //    TableVO.TableStatus.Selected => TableVO.TableStatus.Reserved,
        //    TableVO.TableStatus.Reserved => TableVO.TableStatus.Seated,
        //    TableVO.TableStatus.Seated => TableVO.TableStatus.Available,
        //    _ => TableVO.TableStatus.Available
        //};
    }


    private int GetTableX(int tableIndex) => 120 + tableIndex % 4 * 180;

    private int GetTableY(int tableIndex) => 110 + tableIndex / 4 * 100;

    private int GetFloorPlanHeight()
        => Math.Max(450, (TableList.Count + 3) / 4 * 100 + 90);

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

    private void PopulateSampleArrivals()
    {
        Arrivals.Clear();
        foreach (var arrival in new[]
        {
            new ArrivalVO
            {
                Time = new TimeSpan(19, 30, 0), GuestName = "Vance Party", PartySize = 4,
                TableName = "Table 04", Tags = "Gluten-Free", Status = ArrivalStatus.Seated, Restaurant = Search.Resturant
            },
            new ArrivalVO
            {
                Time = new TimeSpan(19, 45, 0), GuestName = "Dr. A. Smith", PartySize = 2,
                TableName = "Table 12", Tags = "VIP", Status = ArrivalStatus.Expected, Restaurant = Search.Resturant
            },
            new ArrivalVO
            {
                Time = new TimeSpan(20, 15, 0), GuestName = "Claire Dupont", PartySize = 6,
                TableName = "Patio Booth P1", Tags = "Birthday", Status = ArrivalStatus.Expected, Restaurant = Search.Resturant
            }
        })
        {
            Arrivals.Add(arrival);
        }
    }

    private static IList<RestaurantVO> CreateSampleVenues()
    {
        return new List<RestaurantVO>
        {
            CreateSampleVenue("Ocean Grill & Raw Bar", "Seafood", 3, 25),
            CreateSampleVenue("Le Petit Manoir", "French", 4, 18),
            CreateSampleVenue("Kuro Omakase", "Japanese", 4, 14),
            CreateSampleVenue("La Trattoria del Sol", "Italian", 2, 20)
        };
    }

    private static RestaurantVO CreateSampleVenue(string name, string cuisine, int priceLevel, int tableCount)
    {
        var venue = new RestaurantVO
        {
            Id = Guid.NewGuid(),
            Name = name,
            PriceLevel = priceLevel,
            Location = "Cape Town",
            FloorList = new List<FloorVO>()
        };
        var floor = new FloorVO { Id = Guid.NewGuid(), Name = "Main floor", Restaurant = venue };
        floor.TableList = CreateSampleTables(tableCount, floor);
        venue.FloorList.Add(floor);
        venue.CuisineList.Add(new RestaurantCuisineVO { Restaurant = venue, Cuisine = new CuisineVO { Name = cuisine } });
        return venue;
    }

    private static IList<TableVO> CreateSampleTables(int tableCount, FloorVO floor)
    {
        var tables = new List<TableVO>();
        for (var index = 0; index < Math.Min(tableCount, 8); index++)
        {
            tables.Add(new TableVO
            {
                Id = Guid.NewGuid(),
                Name = $"T-{index + 1:00}",
                Capacity = index % 3 == 0 ? 4 : 2,
                GuestCount = index % 3 == 0 ? 4 : 2,
                Zone = index % 2 == 0 ? "Indoor" : "Terrace",
                Status = index switch
                {
                    1 => TableVO.TableStatus.Reserved,
                    2 => TableVO.TableStatus.Selected,
                    _ => TableVO.TableStatus.Available
                },
                Floor = floor
            });
        }

        return tables;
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