using Business;
using Data.DTO;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace FDM;

public interface IDashboardFDM
{
    Task<IList<RestaurantVO>> GetOperationsVenuesAsync();
    Task<IList<RestaurantVO>> GetResturantList();
    Task<IList<BookingVO>> GetBookingList(BookingSH search);
    Task<BookingDashboardSummaryDTO> GetBookingSummary(IList<BookingVO> bookingList , BookingSH search);
    Task<IList<TableVO>> GetTableListBy(RestaurantVO? resturant);
    Task<IList<FloorVO>> GetFloorListBy(RestaurantVO resturant);
    Task ChangeBookingStatus(BookingVO booking , BookingVO.BookingStatus status);
    Task<BulkStatusChangeResult> ChangeBookingStatuses(IList<BookingVO> bookings , BookingVO.BookingStatus status);
    bool CanChangeBookingStatus(BookingVO booking , BookingVO.BookingStatus status);
    Task ChangeTableStatus(TableVO table , TableVO.TableStatus status);
    Task<IList<ArrivalVO>> GetArrivalList(RestaurantVO resturant);
    Task ChangeStatus(ArrivalVO arrival , ArrivalVO.ArrivalStatus status);
    Task ProcessSite();
}

public class DashboardFDM : IDashboardFDM
{
    private readonly DashboardBE _be = new();

    public async Task<IList<RestaurantVO>> GetOperationsVenuesAsync()
        => await _be.GetOperationsVenuesAsync();

    //public async Task GetBookingList(DashboardSH search)
    //    => _be.GetResturantDetailsBy(se)

    public async Task<IList<RestaurantVO>> GetResturantList()
        => await new RestaurantBE().GetResturantList();

    public async Task<IList<BookingVO>> GetBookingList(BookingSH search)
        => await new BookingBE().GetBookingBy(search);

    public async Task<BookingDashboardSummaryDTO> GetBookingSummary(IList<BookingVO> bookingList , BookingSH search)
        => await _be.BuildBookingSummary(bookingList, search);

    public async Task<IList<TableVO>> GetTableListBy(RestaurantVO? resturant)
        => await _be.GetTableListBy(resturant);

    public async Task<IList<FloorVO>> GetFloorListBy(RestaurantVO resturant)
        => await new FloorBE().GetFloorListBy(resturant);

    public async Task ChangeBookingStatus(BookingVO booking , BookingVO.BookingStatus status)
        => await new BookingBE().ChangeBookingStatus(booking , status);

    public async Task<BulkStatusChangeResult> ChangeBookingStatuses(IList<BookingVO> bookings , BookingVO.BookingStatus status)
        => await new BookingBE().ChangeBookingStatuses(bookings , status);

    public bool CanChangeBookingStatus(BookingVO booking , BookingVO.BookingStatus status)
        => new BookingBE().CanChangeBookingStatus(booking , status);

    public async Task ChangeTableStatus(TableVO table , TableVO.TableStatus status)
        => await new TableBE().ChangeStatus(table , status);

    public async Task<IList<ArrivalVO>> GetArrivalList(RestaurantVO resturant)
        => await new ArrivalBE().GetArrivalList(resturant);

    public async Task ChangeStatus(ArrivalVO arrival , ArrivalVO.ArrivalStatus status)
        => await new ArrivalBE().ChangeStatus(arrival , status);

    public async Task ProcessSite()
        => await new SiteBE().ProcessSite();
}
