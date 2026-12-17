using Business.Common;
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
using Data.VO.Operations;
using Data.VO.Restaurant;
using static Data.VO.Booking.BookingVO;

namespace Business;

public class BookingBE
{
    private readonly BookingDAO _dao;

    public BookingBE()
        : this(new BookingDAO())
    {
    }

    public BookingBE(BookingDAO dao)
    {
        _dao = dao ?? throw new ArgumentNullException(nameof(dao));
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

                        await SetTableStatusAsync(booking.BookingTable , TableVO.TableStatus.Seated);
                        booking.Arrival = new ArrivalBE().GetNew();
                        booking.Arrival.Booking = booking;
                        booking.Arrival.ArrivalTable = booking.BookingTable;

                        DateTime utcNow = DateTime.UtcNow;
                        booking.Arrival.FromDateTimeUTC = utcNow;
                        
                        booking.Arrival.PartySize = booking.GuestCount;
                        booking.Arrival.Status = ArrivalVO.ArrivalStatus.Arrived;

                        booking = await Persist(booking);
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
                            await SetTableStatusAsync(booking.BookingTable , TableVO.TableStatus.Available);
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
                            await SetTableStatusAsync(booking.BookingTable , TableVO.TableStatus.Available);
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

    private async Task SetTableStatusAsync(TableVO table , TableVO.TableStatus status)
    {
        table.Status = status;
        await _dao.Update(table , nameof(TableVO.Status) , status);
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
            
            table.Status = TableVO.TableStatus.Reserved;            
        }

        foreach (TableVO table in tableList.Where(x => !bookingList.Any(y => y.BookingTable?.Id == x.Id)))
        {   
            table.Status = TableVO.TableStatus.Available;
        }
        if (booking.BookingTable is not null
            && tableList.FirstOrDefault(x => x.Id == booking.BookingTable?.Id) is TableVO bookingTable
            && bookingTable.Status == TableVO.TableStatus.Reserved)
        {
            booking.BookingTable = null;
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
        if (!UserSessionManager.IskeyExist || UserSessionManager.CurrentUser.Customer is null)
            throw new AppException(ErrorCode.AccessDenied);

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

        booking.Customer = UserSessionManager.CurrentUser.Customer;

        //booking.Restaurant = (await new RestaurantBE().GetRestaurantLsitBy(new()))[0];
        booking.Restaurant = await new RestaurantDAO().GetRestaurantBy(restaurantId);

        if(booking.Restaurant is null)
            throw new AppException(ErrorCode.ObjectNotFound , Resources.Restaurant);
        //throw new AppException(ErrorCode.NotFound , $"Restaurant with id '{restaurantId}' not found.");

        return booking;
    }

    public virtual async Task<BookingVO> Persist(BookingVO booking)
    {
        await Validation(booking);
        bool isNew = booking.Id == Guid.Empty;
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
        await _dao.GetNextUniqueCode(booking);
        await _dao.GetNextUniqueNumber(booking);

        if(booking.BookingTable is null)
            throw new AppException(ErrorCode.FieldIsRequired, nameof(booking.BookingTable));

        Validation1Tap(booking);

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
                "the selected table is no longer available for this time");
        }
    }

    private void Validation1Tap(BookingVO booking)
    {
        if (UserSessionManager.IskeyExist && UserSessionManager.CurrentUser.Type == Data.VO.UserVO.UserType.Client)
        {
            if (booking.GuestCount <= 0)
                throw new AppException(ErrorCode.FieldIsRequired , nameof(booking.GuestCount));
            if (booking.FromDateTimeUTC < DateTime.UtcNow.AddMinutes(-5))
                throw new AppException(ErrorCode.InvalidValue , "From Time" , booking.FromDateTimeLocal.ToShortTimeString());
            if (booking.FromDateTimeUTC > booking.ToDateTimeUTC)
                throw new AppException(ErrorCode.InvalidValue , nameof(booking.ToDateTimeUTC) , booking.ToDateTimeLocal.ToShortTimeString());
        }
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
