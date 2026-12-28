using Business;
using Data.DAO;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;

namespace FDM;

public class BookingFDM
{
    private BookingBE _be = new();

    public async Task CheckAvilableTables(BookingVO booking , IList<FloorVO> floorList)
        => await _be.CheckAvilableTables(booking , floorList);

    public async Task<IList<TimeSpan>> GetAvailableStartTimes(
        BookingVO booking ,
        IList<FloorVO> floorList ,
        TimeSpan? diningDuration = null)
        => await _be.GetAvailableStartTimes(booking , floorList , diningDuration);

    public async Task<IList<TimeSpan>> GetAvailableStartTimesForRestaurant(
        Guid restaurantId,
        DateOnly date,
        int partySize,
        TimeSpan? diningDuration,
        TimeZoneInfo zone)
        => await _be.GetAvailableStartTimesForRestaurant(
            restaurantId,
            date,
            partySize,
            diningDuration,
            zone);

    public async Task<IReadOnlyDictionary<Guid, IList<TimeSpan>>> GetAvailableStartTimesForRestaurants(
        IReadOnlyList<Guid> restaurantIds,
        DateOnly date,
        int partySize,
        TimeSpan? diningDuration,
        TimeZoneInfo zone,
        CancellationToken cancellationToken = default)
        => await _be.GetAvailableStartTimesForRestaurants(
            restaurantIds,
            date,
            partySize,
            diningDuration,
            zone,
            cancellationToken);

    public async Task<IList<BookingVO>> GetBookingBy(BookingSH search)
        => await _be.GetBookingBy(search);

    public async Task<BookingVO> GetBookingBy(Guid id)
        => await _be.GetBookingBy(id);

    public async Task<BookingVO> GetNew(Guid restaurantId)
        => await _be.GetNew(restaurantId);

    public async Task<BookingVO> Persist(BookingVO booking)
        => await _be.Persist(booking);

    public async Task ChangeBookingStatus(
        BookingVO booking ,
        BookingVO.BookingStatus status)
        => await _be.ChangeBookingStatus(booking , status);

    public async Task ValidateTap(int tab , BookingVO booking)
        => await _be.ValidateTap(tab, booking);

    public async Task ProcessSite()
        => await new SiteBE().ProcessSite();

    public async Task<BookingVO> ReBook(Guid bookingId)
        => await _be.ReBook(bookingId);
}
