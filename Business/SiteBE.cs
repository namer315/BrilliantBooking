using Data.Search;
using Data.VO.Booking;
using Data.VO.Operations;
using System;
using System.Collections.Generic;
using System.Text;

namespace Business;

public class SiteBE
{
    private static BookingBE _bookingBE = new();
    private static ArrivalBE _arrivalBE = new();

    public async Task ProcessSite()
    {
        try
        {
            DateTime nowUTC = DateTime.UtcNow;
            BookingSH bookingSH = new BookingSH();
            bookingSH.BeforeDateTimeUTC = nowUTC;
            bookingSH.BookingStatusList.Add(BookingVO.BookingStatus.Active);
            bookingSH.BookingStatusList.Add(BookingVO.BookingStatus.CheckedIn);


            IList<BookingVO> bookingList = await _bookingBE.GetBookingBy(bookingSH);

            foreach (BookingVO booking in bookingList)
            {
                TimeSpan bookingDuration = booking.ToDateTimeUTC - booking.FromDateTimeUTC;
                DateTime halfWayUTC = booking.FromDateTimeUTC + (bookingDuration / 2);
                switch (booking.Status)
                {
                    case BookingVO.BookingStatus.Active:
                    {
                        if (halfWayUTC < nowUTC)
                        {
                            await _bookingBE.ChangeBookingStatus(booking , BookingVO.BookingStatus.Cancelled);
                        }
                    }
                    break;
                    case BookingVO.BookingStatus.CheckedIn:
                    {
                        if (booking.ToDateTimeUTC > nowUTC)
                            continue;

                        if (booking.Arrival is null || booking.Arrival.Status == ArrivalVO.ArrivalStatus.Completed)
                            await _bookingBE.ChangeBookingStatus(booking , BookingVO.BookingStatus.Completed);
                        else
                        {
                            await _arrivalBE.ChangeStatus(booking.Arrival , ArrivalVO.ArrivalStatus.Completed);

                        }

                        /*switch (booking.Arrival.Status)
                        {
                            case ArrivalVO.ArrivalStatus.Arrived:
                                break;
                            case ArrivalVO.ArrivalStatus.Seated:
                            {
                                await _arrivalBE.ChangeStatus(booking.Arrival , ArrivalVO.ArrivalStatus.Completed);
                            }
                            break;
                            case ArrivalVO.ArrivalStatus.Completed:
                            case ArrivalVO.ArrivalStatus.NoShow:
                            case ArrivalVO.ArrivalStatus.Cancelled:
                                break;
                        }*/
                    }
                    break;
                }
            }
        }
        catch(Exception ex)
        {

        }
    }
}
