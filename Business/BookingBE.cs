using Business.Common;
using Data;
using Business.Extensions;
using Data.DAO;
using Data.DTO;
using Data.DTO.Common;
using Data.Exceptions;
using Data.Extensions;
using Data.Localization;
using Data.Managers;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;
using static Data.VO.Booking.BookingVO;
using System.Collections.Concurrent;

namespace Business;

public class BookingBE
{
    private static readonly ConcurrentDictionary<string, byte> PersistLocks = new();
    private readonly AsyncLocal<BookingVO?> _checkInBooking = new();
    private readonly BookingDAO _dao;
    private readonly RestaurantDAO _restaurantDao;

    public BookingBE()
        : this(new BookingDAO(), new RestaurantDAO())
    {
    }

    public BookingBE(BookingDAO dao)
        : this(dao, new RestaurantDAO())
    {
    }

    public BookingBE(BookingDAO dao, RestaurantDAO restaurantDao)
    {
        _dao = dao ?? throw new ArgumentNullException(nameof(dao));
        _restaurantDao = restaurantDao ?? throw new ArgumentNullException(nameof(restaurantDao));
    }

    public bool CanChangeBookingStatus(BookingVO booking , BookingStatus status)
    {
        if (booking is null)
            return false;

        return booking.Status switch
        {
            BookingStatus.Active => status is BookingStatus.CheckedIn or BookingStatus.Cancelled ,
            BookingStatus.CheckedIn => status is BookingStatus.Completed or BookingStatus.Cancelled ,
            BookingStatus.Cancelled => status == BookingStatus.CheckedIn
                && booking.ToDateTimeUTC >= DateTime.UtcNow ,
            _ => false
        };
    }

    public virtual async Task ChangeBookingStatus(BookingVO booking , BookingStatus status)
    {
        if (booking is null || booking.Id == Guid.Empty)
            throw new AppException(ErrorCode.ObjectNotFound , nameof(BookingVO));

        booking = await _dao.GetBookingBy(booking.Id);
        if (booking is null)
            throw new AppException(ErrorCode.ObjectNotFound , nameof(BookingVO));

        switch (booking.Status)
        {
            case BookingStatus.Active:
            {
                switch (status)
                {
                    case BookingStatus.CheckedIn:
                        booking.Status = status;
                        if (booking.BookingTable is null)
                            throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.BookingTable));

                        booking.BookingTable.Status = TableVO.TableStatus.Seated;
                        booking.Arrival = new ArrivalBE().GetNew();
                        booking.Arrival.Booking = booking;
                        booking.Arrival.ArrivalTable = booking.BookingTable;

                        DateTime utcNow = DateTime.UtcNow;
                        booking.Arrival.FromDateTimeUTC = utcNow;
                        
                        booking.Arrival.PartySize = booking.GuestCount;
                        booking.Arrival.Status = ArrivalVO.ArrivalStatus.Arrived;

                        booking = await PersistCheckInAsync(booking);
                        break;
                    case BookingStatus.Cancelled:
                        booking.Status = status;
                        await _dao.Update(booking , nameof(BookingVO.Status) , booking.Status);
                        if (booking.Arrival is not null)
                        {
                            booking.Arrival.Status = ArrivalVO.ArrivalStatus.Cancelled;
                            await _dao.Update(booking.Arrival , nameof(ArrivalVO.Status) , booking.Arrival.Status);
                        }
                        if (booking.BookingTable is not null)
                            booking.BookingTable.Status = TableVO.TableStatus.Available;
                        break;
                    default:
                        throw new AppException(
                            ErrorCode.BookingStatusChangeNotAllowed,
                            booking.Status,
                            status);
                }
            }
            break;
            case BookingStatus.CheckedIn:
            {
                switch (status)
                {
                    case BookingStatus.Completed:
                    case BookingStatus.Cancelled:
                    {
                        booking.Status = status;
                        await _dao.Update(booking , nameof(BookingVO.Status) , booking.Status);
                        if (booking.Arrival is not null)
                        {
                            booking.Arrival.Status = status == BookingStatus.Completed
                                ? ArrivalVO.ArrivalStatus.Completed
                                : ArrivalVO.ArrivalStatus.Cancelled;
                            await _dao.Update(booking.Arrival , nameof(ArrivalVO.Status) , booking.Arrival.Status);
                        }
                        if (booking.BookingTable is not null)
                            booking.BookingTable.Status = TableVO.TableStatus.Available;
                    }
                        break;
                    default:
                        throw new AppException(
                            ErrorCode.BookingStatusChangeNotAllowed,
                            booking.Status,
                            status);
                }
            }
            break;
            //case BookingStatus.Completed:
            //    break;
            //case BookingStatus.Past:
            //    break;
            case BookingStatus.Cancelled:
            {
                switch (status)
                {
                    case BookingStatus.CheckedIn:
                    {
                        if(booking.ToDateTimeUTC < DateTime.UtcNow)
                            throw new AppException(
                                ErrorCode.BookingStatusChangeNotAllowed ,
                                booking.Status ,
                                status);

                        booking.Status = BookingStatus.Active;
                        await _dao.Update(booking , nameof(BookingVO.Status) , booking.Status);
                        await ChangeBookingStatus(booking , BookingStatus.CheckedIn);
                    }
                    break;
                    default:
                        throw new AppException(
                            ErrorCode.BookingStatusChangeNotAllowed ,
                            booking.Status ,
                            status);
                }
            }
            break;
            break;
            default:
                throw new AppException(
                    ErrorCode.BookingStatusChangeNotAllowed ,
                    booking.Status ,
                    status);
                break;
        }
    }

    public virtual async Task<BulkStatusChangeResult> ChangeBookingStatuses(
        IList<BookingVO> bookings ,
        BookingStatus status)
    {
        if (bookings is null || bookings.Count == 0)
            return new BulkStatusChangeResult(0 , 0 , Array.Empty<string>());

        var errors = new List<string>();
        var successCount = 0;

        foreach (BookingVO booking in bookings)
        {
            try
            {
                await ChangeBookingStatus(booking , status);
                successCount++;
            }
            catch (Exception ex)
            {
                var reference = string.IsNullOrWhiteSpace(booking.Reference)
                    ? booking.Id.ToString()
                    : booking.Reference;
                errors.Add($"{reference}: {ex.Message}");
            }
        }

        return new BulkStatusChangeResult(successCount , errors.Count , errors);
    }

    public virtual async Task<IList<TimeSpan>> GetAvailableStartTimes(
        BookingVO booking ,
        IList<FloorVO> floorList ,
        TimeSpan? diningDuration = null)
    {
        if (booking?.Restaurant is null || floorList is null)
            return Array.Empty<TimeSpan>();

        IList<TableVO> tableList = floorList.SelectMany(x => x.TableList).ToList();
        if (tableList.Count == 0)
            return Array.Empty<TimeSpan>();

        TimeSpan duration = diningDuration
            ?? (booking.ToDateTimeUTC > booking.FromDateTimeUTC
                ? booking.ToDateTimeUTC - booking.FromDateTimeUTC
                : TimeSpan.FromHours(1));
        if (duration <= TimeSpan.Zero)
            duration = TimeSpan.FromHours(1);

        DateTime localDate = booking.FromDateTimeLocal.Date;
        RestaurantHourVO? openingHour = booking.Restaurant.OpeningHourList
            .FirstOrDefault(hour => hour.Day == localDate.DayOfWeek);

        if (openingHour?.IsClosed == true)
            return Array.Empty<TimeSpan>();

        TimeSpan openingTime = openingHour?.OpenTime?.ToTimeSpan() ?? TimeSpan.FromHours(10);
        TimeSpan closingTime = openingHour?.CloseTime?.ToTimeSpan() ?? TimeSpan.FromHours(22);

        if (closingTime <= openingTime)
            return Array.Empty<TimeSpan>();

        TimeZoneInfo zone = booking.TimeZoneInfo ?? TimeZoneInfo.Local;
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow , zone);
        DateTime localDayStart = localDate + openingTime;
        DateTime localDayEnd = localDate + closingTime;

        DateTime utcDayStart = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localDayStart , DateTimeKind.Unspecified) ,
            zone);
        DateTime utcDayEnd = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(localDayEnd , DateTimeKind.Unspecified) ,
            zone);

        IList<BookingVO> bookingList = await _dao.GetBookingBy(new BookingSH
        {
            Resturant = booking.Restaurant ,
            FromDateTimeUTC = utcDayStart ,
            ToDateTimeUTC = utcDayEnd ,
            IgnoreBooking = booking ,
            BookingStatusList = new List<BookingVO.BookingStatus>
            {
                BookingVO.BookingStatus.Active ,
                BookingVO.BookingStatus.CheckedIn
            }
        });

        var available = new List<TimeSpan>();
        for (TimeSpan start = openingTime ; start.Add(duration) <= closingTime ; start += TimeSpan.FromMinutes(30))
        {
            DateTime startLocal = localDate + start;
            if (startLocal <= localNow)
                continue;

            DateTime endLocal = startLocal.Add(duration);
            DateTime startUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(startLocal , DateTimeKind.Unspecified) ,
                zone);
            DateTime endUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(endLocal , DateTimeKind.Unspecified) ,
                zone);

            bool hasAvailableTable = tableList.Any(table =>
            {
                if (table.Status == TableVO.TableStatus.Seated
                    || GetEffectiveCapacity(table) < booking.GuestCount)
                    return false;

                return !bookingList.Any(existing =>
                    existing.BookingTable?.Id == table.Id
                    && existing.FromDateTimeUTC < endUtc
                    && existing.ToDateTimeUTC > startUtc);
            });

            if (hasAvailableTable)
            {
                available.Add(start);
            }
        }

        return available;
    }

    public virtual async Task<IList<TimeSpan>> GetAvailableStartTimesForRestaurant(
        Guid restaurantId,
        DateOnly date,
        int partySize,
        TimeSpan? diningDuration,
        TimeZoneInfo zone)
    {
        IReadOnlyDictionary<Guid, IList<TimeSpan>> availability =
            await GetAvailableStartTimesForRestaurants(
                [restaurantId],
                date,
                partySize,
                diningDuration,
                zone);

        return availability.TryGetValue(restaurantId, out IList<TimeSpan> times)
            ? times
            : Array.Empty<TimeSpan>();
    }

    public virtual async Task<IReadOnlyDictionary<Guid, IList<TimeSpan>>> GetAvailableStartTimesForRestaurants(
        IReadOnlyList<Guid> restaurantIds,
        DateOnly date,
        int partySize,
        TimeSpan? diningDuration,
        TimeZoneInfo zone,
        CancellationToken cancellationToken = default)
    {
        Guid[] ids = restaurantIds?
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray() ?? Array.Empty<Guid>();

        Dictionary<Guid, IList<TimeSpan>> emptyResult = ids.ToDictionary(
            id => id,
            _ => (IList<TimeSpan>)Array.Empty<TimeSpan>());

        if (ids.Length == 0)
        {
            return emptyResult;
        }

        if (partySize < 1)
        {
            return emptyResult;
        }

        TimeSpan duration = diningDuration is { } requested
            && requested > TimeSpan.Zero
                ? requested
                : TimeSpan.FromHours(1);
        TimeZoneInfo effectiveZone = zone ?? TimeZoneInfo.Local;

        return await NHibernateRepository.RunWithDedicatedSessionAsync(
            async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                IList<RestaurantAvailabilityDTO> restaurants =
                    await _restaurantDao.GetRestaurantsForAvailabilityBy(ids);
                cancellationToken.ThrowIfCancellationRequested();

                DateTime localDayStart = date.ToDateTime(TimeOnly.MinValue);
                DateTime localDayEnd = localDayStart.AddDays(1);
                DateTime utcDayStart = TimeZoneInfo.ConvertTimeToUtc(
                    DateTime.SpecifyKind(localDayStart, DateTimeKind.Unspecified),
                    effectiveZone);
                DateTime utcDayEnd = TimeZoneInfo.ConvertTimeToUtc(
                    DateTime.SpecifyKind(localDayEnd, DateTimeKind.Unspecified),
                    effectiveZone);

                IList<BookingAvailabilityDTO> bookings =
                    await _dao.GetBookingAvailabilityBy(
                        ids,
                        utcDayStart,
                        utcDayEnd,
                        new List<BookingVO.BookingStatus>
                        {
                            BookingVO.BookingStatus.Active,
                            BookingVO.BookingStatus.CheckedIn
                        });
                cancellationToken.ThrowIfCancellationRequested();

                ILookup<Guid, BookingAvailabilityDTO> bookingsByRestaurant =
                    bookings.ToLookup(booking => booking.RestaurantId);

                Dictionary<Guid, IList<TimeSpan>> result = ids.ToDictionary(
                    id => id,
                    _ => (IList<TimeSpan>)Array.Empty<TimeSpan>());

                foreach (RestaurantAvailabilityDTO restaurant in restaurants)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    result[restaurant.RestaurantId] = CalculateAvailableStartTimes(
                        restaurant,
                        bookingsByRestaurant[restaurant.RestaurantId].ToArray(),
                        date,
                        partySize,
                        duration,
                        effectiveZone);
                }

                return (IReadOnlyDictionary<Guid, IList<TimeSpan>>)result;
            },
            cancellationToken);
    }

    private static IList<TimeSpan> CalculateAvailableStartTimes(
        RestaurantAvailabilityDTO restaurant,
        IList<BookingAvailabilityDTO> bookingList,
        DateOnly date,
        int partySize,
        TimeSpan duration,
        TimeZoneInfo zone)
    {
        DateTime localDate = date.ToDateTime(TimeOnly.MinValue);
        RestaurantHourAvailabilityDTO? openingHour =
            restaurant.Hours.FirstOrDefault(hour => hour.Day == localDate.DayOfWeek);

        if (openingHour?.IsClosed == true)
        {
            return Array.Empty<TimeSpan>();
        }

        TimeSpan openingTime = openingHour?.OpenTime ?? TimeSpan.FromHours(10);
        TimeSpan closingTime = openingHour?.CloseTime ?? TimeSpan.FromHours(22);
        if (closingTime <= openingTime)
        {
            return Array.Empty<TimeSpan>();
        }

        if (duration <= TimeSpan.Zero)
        {
            duration = TimeSpan.FromHours(1);
        }

        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        var available = new List<TimeSpan>();

        for (TimeSpan start = openingTime; start.Add(duration) <= closingTime; start += TimeSpan.FromMinutes(30))
        {
            DateTime startLocal = localDate + start;
            if (startLocal <= localNow)
            {
                continue;
            }

            DateTime endLocal = startLocal.Add(duration);
            DateTime startUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(startLocal, DateTimeKind.Unspecified),
                zone);
            DateTime endUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(endLocal, DateTimeKind.Unspecified),
                zone);

            bool hasAvailableTable = restaurant.Tables.Any(table =>
            {
                if (table.Capacity < partySize)
                {
                    return false;
                }

                return !bookingList.Any(existing =>
                    existing.TableId == table.TableId
                    && existing.FromDateTimeUTC < endUtc
                    && existing.ToDateTimeUTC > startUtc);
            });

            if (hasAvailableTable)
            {
                available.Add(start);
            }
        }

        return available;
    }

    private static int GetEffectiveCapacity(TableVO table)
    {
        return table.GuestCount > 0
            ? table.GuestCount
            : table.Capacity;
    }

    public virtual async Task CheckAvilableTables(BookingVO booking , IList<FloorVO> floorList)
    {
        IList<TableVO> tableList = floorList.SelectMany(x => x.TableList).ToList();
        IList<BookingVO> bookingList = await _dao.GetBookingBy(new BookingSH()
        {
            Resturant = booking.Restaurant ,
            FromDateTimeUTC = booking.FromDateTimeUTC ,
            ToDateTimeUTC = booking.ToDateTimeUTC ,
            IgnoreBooking = booking ,
            BookingStatusList = new List<BookingVO.BookingStatus>
            {
                BookingVO.BookingStatus.Active ,
                BookingVO.BookingStatus.CheckedIn
            }
            //Date = booking.Date ,
            //FromTime = booking.FromTime ,
            //ToTime = booking.ToTime
        });

        foreach (BookingVO existBooking in bookingList)
        {
            TableVO table = tableList.FirstOrDefault(x => x.Id == existBooking.BookingTable?.Id);

            if (table is null 
                || existBooking.ToDateTimeUTC == booking.FromDateTimeUTC
                || existBooking.FromDateTimeUTC == booking.ToDateTimeUTC)
                continue;

            table.Status = existBooking.Status == BookingVO.BookingStatus.CheckedIn
                ? TableVO.TableStatus.Seated
                : TableVO.TableStatus.Reserved;
        }

        foreach (TableVO table in tableList)
        {
            bool isOverlapping = bookingList.Any(existing =>
                existing.BookingTable?.Id == table.Id
                && existing.FromDateTimeUTC < booking.ToDateTimeUTC
                && existing.ToDateTimeUTC > booking.FromDateTimeUTC);

            if (!isOverlapping)
            {
                table.Status = booking.BookingTable?.Id == table.Id
                    && GetEffectiveCapacity(table) >= booking.GuestCount
                    ? TableVO.TableStatus.Selected
                    : TableVO.TableStatus.Available;
            }
        }
        if (booking.BookingTable is not null
            && tableList.FirstOrDefault(x => x.Id == booking.BookingTable?.Id) is TableVO bookingTable
            && (bookingTable.Status == TableVO.TableStatus.Reserved
                || bookingTable.Status == TableVO.TableStatus.Seated
                || GetEffectiveCapacity(bookingTable) < booking.GuestCount))
        {
            booking.BookingTable = null;
        }

        if (booking.BookingTable is null && booking.GuestCount >= 1)
        {
            TableVO defaultTable = tableList
                .Where(table =>
                    table.Status == TableVO.TableStatus.Available
                    && GetEffectiveCapacity(table) >= booking.GuestCount)
                .OrderBy(table => GetEffectiveCapacity(table))
                .FirstOrDefault();

            if (defaultTable is not null)
            {
                booking.BookingTable = defaultTable;
                defaultTable.Status = TableVO.TableStatus.Selected;
            }
        }
    }

    public virtual async Task<IList<BookingVO>> GetBookingBy(BookingSH search)
    {
        //if(!UserSessionManager.IskeyExist
        //    || (UserSessionManager.CurrentUser.Type == Data.VO.UserVO.UserType.Client && UserSessionManager.CurrentUser.Customer is null)
        //    || (UserSessionManager.CurrentUser.Type == Data.VO.UserVO.UserType.Owner && search.Resturant is null))
        //    throw new AppException(ErrorCode.AccessDenied);
        IList<BookingVO> bookingList = await _dao.GetBookingBy(search);
        foreach (BookingVO booking in bookingList)
        {
            booking.TimeZoneInfo = search.TimeZoneInfo;
            RestoreDietaryRequirements(booking);
        }
        return bookingList;
    }

    public virtual async Task<BookingVO> GetBookingBy(Guid id)
    {
        BookingVO booking = await _dao.GetBookingBy(id);
        if (booking is not null)
        {
            RestoreDietaryRequirements(booking);
        }
        return booking;
    }

    public async Task<BookingVO> GetNew(Guid restaurantId)
    {
        BookingVO booking = new();

        await _dao.GetNextUniqueCode(booking);
        await _dao.GetNextUniqueNumber(booking);

        //booking.Reference = "TBL-8942-CPT";
        booking.GuestCount = 2;

        DateTime utcNow = DateTime.UtcNow.AddHours(1);
        booking.FromDateTimeUTC = utcNow;
        booking.ToDateTimeUTC = utcNow.AddHours(1);
        //booking.Date = DateOnly.FromDateTime(utcNow);
        //booking.FromTime = utcNow.TimeOfDay;
        //booking.ToTime = utcNow.AddHours(1).TimeOfDay;

        if (UserSessionManager.IskeyExist
            && UserSessionManager.CurrentUser?.Customer is not null)
        {
            booking.Customer = UserSessionManager.CurrentUser.Customer;
        }
        else
        {
            booking.Customer = new CustomerVO();
        }

        //booking.Restaurant = (await new RestaurantBE().GetRestaurantLsitBy(new()))[0];
        booking.Restaurant = await new RestaurantDAO().GetRestaurantBy(restaurantId);

        if(booking.Restaurant is null)
            throw new AppException(ErrorCode.ObjectNotFound , Resources.Restaurant);
        //throw new AppException(ErrorCode.NotFound , $"Restaurant with id '{restaurantId}' not found.");

        return booking;
    }

    private async Task<BookingVO> PersistCheckInAsync(BookingVO booking)
    {
        // Keep virtual Persist behavior, but exempt only this loaded booking in this async flow.
        BookingVO? previous = _checkInBooking.Value;
        _checkInBooking.Value = booking;
        try
        {
            return await Persist(booking);
        }
        finally
        {
            _checkInBooking.Value = previous;
        }
    }

    public virtual async Task<BookingVO> Persist(BookingVO booking)
    {
        if (booking is null)
            throw new AppException(ErrorCode.FieldIsRequired , nameof(BookingVO));
        if (booking.Customer is null)
            throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.Customer));
        if (string.IsNullOrWhiteSpace(booking.Customer.Name))
            throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.Customer.Name));
        if (booking.Customer.Id == Guid.Empty
            && string.IsNullOrWhiteSpace(booking.Customer.Email))
            throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.Customer.Email));
        if (booking.Customer.Id == Guid.Empty
            && string.IsNullOrWhiteSpace(booking.Customer.Phone))
            throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.Customer.Phone));

        string persistKey = string.Join(
            ":" ,
            booking.Customer?.Id ?? Guid.Empty ,
            booking.Restaurant?.Id ?? Guid.Empty ,
            booking.BookingTable?.Id ?? Guid.Empty ,
            booking.FromDateTimeUTC.Ticks ,
            booking.ToDateTimeUTC.Ticks);

        if (!PersistLocks.TryAdd(persistKey , 1))
        {
            throw new AppException(
                ErrorCode.InvalidValue ,
                nameof(booking.BookingTable) ,
                "this reservation is already being confirmed");
        }

        try
        {
            await Validation(booking);
            bool isNew = booking.Id == Guid.Empty;
            if (booking.Customer.Id == Guid.Empty)
            {
                booking.Customer = await _dao.Merge(booking.Customer);
            }
            booking.BookingConfirmed = true;
            if (isNew && string.IsNullOrWhiteSpace(booking.ConfirmationCode))
            {
                booking.ConfirmationCode = $"#TBL-{booking.Number:D4}-CPT";
            }
            SyncDietaryRequirements(booking);
            booking = await _dao.Merge(booking);

            if(isNew)
            {
                EmailDTO email = EmailBuilderBE.CreateBookingEmail(booking);
                //await EmailBE.SendAsync(email);
            }

            return booking;
        }
        finally
        {
            PersistLocks.TryRemove(persistKey , out _);
        }
    }

    public async Task ValidateTap(int tab , BookingVO booking)
    {
        switch(tab)
        {
            case 1:
                Validation1Tap(booking);
                break;
        }
    }

    private async Task Validation(BookingVO booking)
    {
        await AssignNextUniqueCode(booking);
        await AssignNextUniqueNumber(booking);

        if(booking.BookingTable is null)
            throw new AppException(ErrorCode.FieldIsRequired, nameof(booking.BookingTable));

        Validation1Tap(booking, allowPastStart: booking.Id != Guid.Empty
            && ReferenceEquals(_checkInBooking.Value, booking));

        if (GetEffectiveCapacity(booking.BookingTable) < booking.GuestCount)
        {
            throw new AppException(
                ErrorCode.InvalidValue ,
                nameof(booking.GuestCount) ,
                $"{booking.BookingTable.Name} seats {GetEffectiveCapacity(booking.BookingTable)} guests");
        }

        if (booking.Restaurant?.OpeningHourList is { Count: > 0 })
        {
            RestaurantHourVO? openingHour = booking.Restaurant.OpeningHourList
                .FirstOrDefault(hour => hour.Day == booking.FromDateTimeLocal.DayOfWeek);

            if (openingHour?.IsClosed == true)
            {
                throw new AppException(
                    ErrorCode.InvalidValue ,
                    nameof(booking.FromDateTimeUTC) ,
                    "the restaurant is closed on this date");
            }

            if (openingHour is not null)
            {
                if (booking.ToDateTimeLocal.Date != booking.FromDateTimeLocal.Date)
                {
                    throw new AppException(
                        ErrorCode.InvalidValue ,
                        nameof(booking.ToDateTimeUTC) ,
                        "cross-midnight reservations are not accepted");
                }

                TimeSpan fromTime = booking.FromDateTimeLocal.TimeOfDay;
                TimeSpan toTime = booking.ToDateTimeLocal.TimeOfDay;
                TimeSpan openTime = openingHour.OpenTime?.ToTimeSpan() ?? TimeSpan.Zero;
                TimeSpan closeTime = openingHour.CloseTime?.ToTimeSpan() ?? TimeSpan.FromHours(24);

                if (fromTime < openTime || toTime > closeTime)
                {
                    throw new AppException(
                        ErrorCode.InvalidValue ,
                        nameof(booking.ToDateTimeUTC) ,
                        $"the dining window must be within {openTime:hh\\:mm}-{closeTime:hh\\:mm}");
                }
            }
        }

        IList<BookingVO> conflictingBookings = await _dao.GetBookingBy(new BookingSH
        {
            Resturant = booking.Restaurant ,
            FromDateTimeUTC = booking.FromDateTimeUTC ,
            ToDateTimeUTC = booking.ToDateTimeUTC ,
            IgnoreBooking = booking ,
            BookingStatusList = new List<BookingVO.BookingStatus>
            {
                BookingVO.BookingStatus.Active ,
                BookingVO.BookingStatus.CheckedIn
            }
        });

        if (conflictingBookings.Any(conflict =>
                conflict.BookingTable?.Id == booking.BookingTable.Id))
        {
            throw new AppException(
                ErrorCode.InvalidValue ,
                nameof(booking.BookingTable) ,
                "an active reservation already exists for this table and time");
        }
    }

    protected virtual async Task AssignNextUniqueCode(BookingVO booking)
        => await _dao.GetNextUniqueCode(booking);

    protected virtual async Task AssignNextUniqueNumber(BookingVO booking)
        => await _dao.GetNextUniqueNumber(booking);

    private void Validation1Tap(BookingVO booking, bool allowPastStart = false)
    {
        if (booking.GuestCount <= 0)
            throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.GuestCount));
        if (!allowPastStart && booking.FromDateTimeUTC < DateTime.UtcNow.AddMinutes(-5))
            throw new AppException(ErrorCode.InvalidValue , "From Time" , booking.FromDateTimeLocal.ToShortTimeString());
        if (booking.FromDateTimeUTC > booking.ToDateTimeUTC)
            throw new AppException(ErrorCode.InvalidValue , nameof(booking.ToDateTimeUTC) , booking.ToDateTimeLocal.ToShortTimeString());
        if (booking.ToDateTimeUTC - booking.FromDateTimeUTC <= TimeSpan.Zero)
            throw new AppException(ErrorCode.InvalidValue , nameof(booking.ToDateTimeUTC) , "the end time must be after the start time");
    }

    public async Task<BookingVO> ReBook(Guid bookingId)
    {
        BookingVO source = await _dao.GetBookingBy(bookingId);
        if (source is null)
        {
            throw new AppException(ErrorCode.ObjectNotFound , nameof(BookingVO));
        }

        RestoreDietaryRequirements(source);
        string[] dietary = source.Dietary.ToArray();
        BookingVO booking = source.EntityClone();
        booking.Dietary.Clear();
        foreach (string item in dietary)
        {
            booking.Dietary.Add(item);
        }

        booking.Id = Guid.Empty;
        booking.Code = string.Empty;
        booking.Number = 0;

        booking.Reference = string.Empty;
        booking.Status = BookingVO.BookingStatus.Active;
        booking.BookingConfirmed = false;
        booking.ConfirmationCode = string.Empty;

        DateTime utcNow = DateTime.UtcNow.AddHours(1);
        booking.FromDateTimeUTC = utcNow;
        booking.ToDateTimeUTC = utcNow.AddHours(1);

        await _dao.GetNextUniqueCode(booking);
        await _dao.GetNextUniqueNumber(booking);

        return booking;
    }

    private static void SyncDietaryRequirements(BookingVO booking)
    {
        booking.DietaryRequirements = string.Join(
            "\n" ,
            booking.Dietary
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Select(item => item.Trim()));
    }

    private static void RestoreDietaryRequirements(BookingVO booking)
    {
        booking.Dietary.Clear();
        if (string.IsNullOrWhiteSpace(booking.DietaryRequirements))
        {
            return;
        }

        foreach (string item in booking.DietaryRequirements
                     .Split(['\r', '\n', '|'] , StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            booking.Dietary.Add(item);
        }
    }
}
