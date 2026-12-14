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
    private ArrivalDAO _dao = new ArrivalDAO();
    private BookingBE _bookingBE = new();
    public async Task ChangeStatus(ArrivalVO arrival , ArrivalVO.ArrivalStatus status)
    {
        arrival = await _dao.GetArrivalBy(arrival.Id);

        switch (arrival.Status)
        {
            case ArrivalVO.ArrivalStatus.Arrived:
            {
                switch (status)
                {
                    case ArrivalVO.ArrivalStatus.Seated:
                    {
                        arrival.Status = ArrivalVO.ArrivalStatus.Seated;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Seated;
                        await Persist(arrival);
                    }
                    break;
                    case ArrivalVO.ArrivalStatus.Cancelled:
                    {
                        arrival.Status = ArrivalVO.ArrivalStatus.Cancelled;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;

                        await Persist(arrival);
                        arrival.Booking.Arrival = null;
                        await _bookingBE.Persist(arrival.Booking);
                    }
                    break;
                    case ArrivalVO.ArrivalStatus.Completed:
                    {
                        arrival.Status = ArrivalVO.ArrivalStatus.Completed;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;
                        await Persist(arrival);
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
                        arrival.Status = ArrivalVO.ArrivalStatus.Completed;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;
                        await Persist(arrival);
                    }
                    break;
                    case ArrivalVO.ArrivalStatus.Cancelled:
                    {
                        arrival.Status = ArrivalVO.ArrivalStatus.Cancelled;
                        arrival.ArrivalTable.Status = TableVO.TableStatus.Available;
                        arrival.Booking.Status= BookingVO.BookingStatus.Cancelled;

                        await Persist(arrival);
                        await _bookingBE.Persist(arrival.Booking);
                    }
                    break;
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
                switch (status)
                {
                    case ArrivalVO.ArrivalStatus.Completed:
                        arrival.Booking.Status = BookingVO.BookingStatus.Cancelled;
                        await Persist(arrival);
                        break;
                }
            }
            break;
            default:
                throw new AppException(
                    ErrorCode.ArrivalStatusChangeNotAllowed ,
                    arrival.Status ,
                    status);
        }
    }

    private async Task<ArrivalVO> Persist(ArrivalVO arrival)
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

    public async Task<IList<ArrivalVO>> GetArrivalList(RestaurantVO resturant)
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
    public async Task<IList<ArrivalVO>> GetArrivalList(ArrivalSH search)
    {
        return await _dao.GetArrivalList(search);
    }

    internal ArrivalVO GetNew()
    {
        ArrivalVO arrival = new ArrivalVO();
        arrival.Status = ArrivalVO.ArrivalStatus.Arrived;
        return arrival;
    }
}
