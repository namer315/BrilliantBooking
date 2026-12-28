namespace Data.DTO;

public sealed class RestaurantAvailabilityDTO
{
    public Guid RestaurantId { get; init; }
    public IList<RestaurantHourAvailabilityDTO> Hours { get; } = new List<RestaurantHourAvailabilityDTO>();
    public IList<TableAvailabilityDTO> Tables { get; } = new List<TableAvailabilityDTO>();
}

public sealed class RestaurantHourAvailabilityDTO
{
    public DayOfWeek Day { get; init; }
    public bool IsClosed { get; init; }
    public TimeSpan? OpenTime { get; init; }
    public TimeSpan? CloseTime { get; init; }
}

public sealed class TableAvailabilityDTO
{
    public Guid TableId { get; init; }
    public int Capacity { get; init; }
}
