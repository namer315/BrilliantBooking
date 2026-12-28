namespace Data.DTO;

public sealed class BookingAvailabilityDTO
{
    public Guid RestaurantId { get; init; }
    public Guid? TableId { get; init; }
    public DateTime FromDateTimeUTC { get; init; }
    public DateTime ToDateTimeUTC { get; init; }
}
