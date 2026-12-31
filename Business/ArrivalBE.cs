using Data.DAO;
using Data.Exceptions;
using Data.Localization;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;
using System;
using System.Collections.Generic;
using System.Text;

namespace Business;

public class ArrivalBE
{
    private readonly ArrivalDAO _dao;
    private readonly BookingBE _bookingBE;

    public ArrivalBE()
        : this(new ArrivalDAO() , new BookingBE())
    {
    }

    public ArrivalBE(ArrivalDAO dao , BookingBE bookingBE)
    {
        _dao = dao ?? throw new ArgumentNullException(nameof(dao));
        _bookingBE = bookingBE ?? throw new ArgumentNullException(nameof(bookingBE));
    }

    public virtual async Task ChangeStatus(ArrivalVO arrival , ArrivalVO.ArrivalStatus status)
    {
        if (arrival is null || arrival.Id == Guid.Empty)
            throw new AppException(ErrorCode.ObjectNotFound , nameof(ArrivalVO));

        arrival = await _dao.GetArrivalBy(arrival.Id);
        if (arrival is null)
            throw new AppException(ErrorCode.ObjectNotFound , nameof(ArrivalVO));

        switch (arrival.Status)
        {
            case ArrivalVO.ArrivalStatus.Arrived:
            {
                switch (status)
                {
                    case ArrivalVO.ArrivalStatus.Seated:
                    {
                        if (arrival.ArrivalTable is null)
                            throw new AppException(ErrorCode.FieldIsRequired , Resources.Table);

                        arrival.Status = ArrivalVO.ArrivalStatus.Seated;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Seated;
                        await Persist(arrival);
                    }
                    break;
                    case ArrivalVO.ArrivalStatus.Cancelled:
                    {
                        if (arrival.ArrivalTable is null)
                            throw new AppException(ErrorCode.FieldIsRequired , Resources.Table);

                        arrival.Status = ArrivalVO.ArrivalStatus.Cancelled;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;

                        await Persist(arrival);
                        if (arrival.Booking is not null)
                        {
                            arrival.Booking.Status = BookingVO.BookingStatus.Cancelled;
                            arrival.Booking.Arrival = null;
                            await _bookingBE.Persist(arrival.Booking);
                        }
                    }
                    break;
                    case ArrivalVO.ArrivalStatus.Completed:
                    {
                        if (arrival.ArrivalTable is null)
                            throw new AppException(ErrorCode.FieldIsRequired , Resources.Table);

                        arrival.Status = ArrivalVO.ArrivalStatus.Completed;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;
                        await Persist(arrival);
                        if (arrival.Booking is not null)
                        {
                            arrival.Booking.Status = BookingVO.BookingStatus.Completed;
                            await _bookingBE.Persist(arrival.Booking);
                        }
                    }
                    break;
                    default:
                        throw new AppException(
                            ErrorCode.ArrivalStatusChangeNotAllowed ,
                            arrival.Status ,
                            status);
                }

                //arrival.Booking.BookingTable.Status = TableVO.TableStatus.Seated;
                //await _dao.Update(arrival.Booking.BookingTable , nameof(TableVO.Status) , arrival.Booking.BookingTable.Status);
            }
            break;
            case ArrivalVO.ArrivalStatus.Seated:
            {
                switch (status)
                {
                    case ArrivalVO.ArrivalStatus.Completed:
                    {
                        if (arrival.ArrivalTable is null)
                            throw new AppException(ErrorCode.FieldIsRequired , Resources.Table);

                        arrival.Status = ArrivalVO.ArrivalStatus.Completed;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;
                        await Persist(arrival);
                        if (arrival.Booking is not null)
                        {
                            arrival.Booking.Status = BookingVO.BookingStatus.Completed;
                            await _bookingBE.Persist(arrival.Booking);
                        }
                    }
                    break;
                    case ArrivalVO.ArrivalStatus.Cancelled:
                    {
                        if (arrival.ArrivalTable is null)
                            throw new AppException(ErrorCode.FieldIsRequired , Resources.Table);

                        arrival.Status = ArrivalVO.ArrivalStatus.Cancelled;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;
                        if (arrival.Booking is not null)
                            arrival.Booking.Status = BookingVO.BookingStatus.Cancelled;

                        await Persist(arrival);
                        if (arrival.Booking is not null)
                            await _bookingBE.Persist(arrival.Booking);
                    }
                    break;
                    default:
                        throw new AppException(
                            ErrorCode.ArrivalStatusChangeNotAllowed ,
                            arrival.Status ,
                            status);
                        break;
                }

            }
            break;
            case ArrivalVO.ArrivalStatus.Cancelled:
            {
                throw new AppException(
                    ErrorCode.ArrivalStatusChangeNotAllowed ,
                    arrival.Status ,
                    status);
            }
            default:
                throw new AppException(
                    ErrorCode.ArrivalStatusChangeNotAllowed ,
                    arrival.Status ,
                    status);
        }
    }

    protected virtual async Task<ArrivalVO> Persist(ArrivalVO arrival)
    {
        await Validation(arrival);
        arrival = await _dao.Merge(arrival);
        return arrival;
    }

    private async Task Validation(ArrivalVO arrival)
    {
        if (arrival.ArrivalTable is null)
            throw new AppException(ErrorCode.FieldIsRequired , Resources.Table);
    }

    public virtual async Task<IList<ArrivalVO>> GetArrivalList(RestaurantVO resturant)
    {
        ArrivalSH search = new ArrivalSH();
        search.StatusList = new List<ArrivalVO.ArrivalStatus>()
        {
            ArrivalVO.ArrivalStatus.Arrived,
            ArrivalVO.ArrivalStatus.Seated,
            //ArrivalVO.ArrivalStatus.Cancelled
        };
        search.Restaurant = resturant;
        return await _dao.GetArrivalList(search);
    }
    public virtual async Task<IList<ArrivalVO>> GetArrivalList(ArrivalSH search)
    {
        return await _dao.GetArrivalList(search);
    }

    public virtual async Task<IList<ArrivalVO>> GetOperationsArrivalsAsync(RestaurantVO restaurant)
        => await _dao.GetArrivalList(new ArrivalSH
        {
            Restaurant = restaurant,
            PageSize = int.MaxValue,
            StatusList = new List<ArrivalVO.ArrivalStatus>
            {
                ArrivalVO.ArrivalStatus.Arrived,
                ArrivalVO.ArrivalStatus.Seated
            }
        });

    public virtual void LinkSeatedArrivalsToTables(
        IList<TableVO> tableList,
        IList<ArrivalVO> arrivalList)
    {
        ArgumentNullException.ThrowIfNull(tableList);
        ArgumentNullException.ThrowIfNull(arrivalList);

        var seatedArrivals = arrivalList
            .Where(arrival => arrival.Status == ArrivalVO.ArrivalStatus.Seated
                && arrival.ArrivalTable is not null)
            .ToList();
        var duplicate = seatedArrivals
            .GroupBy(arrival => arrival.ArrivalTable!.Id)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicate is not null)
            throw new InvalidOperationException(
                $"Multiple seated arrivals reference table {duplicate.Key}.");

        foreach (var table in tableList)
            table.Arrival = null;

        var tablesById = tableList.ToDictionary(table => table.Id);
        foreach (var arrival in seatedArrivals)
        {
            if (tablesById.TryGetValue(arrival.ArrivalTable!.Id, out var table))
                table.Arrival = arrival;
        }
    }

    internal ArrivalVO GetNew()
    {
        ArrivalVO arrival = new ArrivalVO();
        arrival.Status = ArrivalVO.ArrivalStatus.Arrived;
        return arrival;
    }
}
