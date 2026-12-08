using Data.Extensions;
using Data.VO.Booking;
using Data.VO.Restaurant;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Data.VO.Operations;

/// <summary>
/// Expected or seated guest party in the shift arrivals stream.
/// Source: Shift Arrivals Stream in index4.html.
/// </summary>
public class ArrivalVO : EntityBase
{
    public virtual DateTime FromDateTimeUTC { get; set; }
    public virtual DateTime? ToDateTimeUTC { get; set; }
    public virtual TimeSpan Time { get; set; }
    public virtual TimeSpan ToTime { get; set; }

    #region UTC - Local
    /// <summary>
    /// Time zone used to interpret Date, FromTime and ToTime. Falls back to the server zone when not set.
    /// </summary>
    public virtual TimeZoneInfo TimeZoneInfo { get; set; }

    private DateTime? _fromDateTime = null;
    /// <summary>
    /// Date + FromTime in TimeZoneInfo. Setting it updates Date and FromTime.
    /// </summary>
    public virtual DateTime FromDateTimeLocal
    {
        get => System.TimeZoneInfo.ConvertTimeFromUtc(FromDateTimeUTC, TimeZoneInfo ?? System.TimeZoneInfo.Local);
        set => FromDateTimeUTC = System.TimeZoneInfo.ConvertTimeToUtc(value, TimeZoneInfo ?? System.TimeZoneInfo.Local);
    }

    /// <summary>
    /// Date + ToTime in TimeZoneInfo. Setting it updates ToTime only.
    /// </summary>
    public virtual DateTime? ToDateTimeLocal
    {
        get => ToDateTimeUTC.HasValue
            ? System.TimeZoneInfo.ConvertTimeFromUtc(ToDateTimeUTC.Value, TimeZoneInfo ?? System.TimeZoneInfo.Local)
            : null;
        set => ToDateTimeUTC = value.HasValue
            ? System.TimeZoneInfo.ConvertTimeToUtc(value.Value, TimeZoneInfo ?? System.TimeZoneInfo.Local)
            : null;
    }
    #endregion UTC - Local
    public virtual string GuestName { get; set; } = string.Empty;
    public virtual int PartySize { get; set; }
    public virtual string TableName { get; set; } = string.Empty;
    public virtual string Tags { get; set; } = string.Empty;
    public virtual ArrivalStatus Status { get; set; } = ArrivalStatus.Arrived;
    public virtual RestaurantVO Restaurant { get; set; }
    public virtual BookingVO Booking { get; set; }
    public virtual TableVO ArrivalTable { get; set; }

    public enum ArrivalStatus
    {
        Expected = 0,
        Arrived = 1,
        Seated = 2,
        Completed = 3,
        NoShow = 4,
        Cancelled = 5
    }

}

public class ArrivalMap : EntityWithIdMapping<ArrivalVO>
{
    public ArrivalMap()
    {
        Map(x => x.FromDateTimeUTC).Not.Nullable();
        Map(x => x.ToDateTimeUTC).Nullable();
        //Map(x => x.Time).Not.Nullable();
        //Map(x => x.ToTime).Not.Nullable();
        Map(x => x.PartySize).Not.Nullable();
        //Map(x => x.TableName).Length(100).Not.Nullable();
        //Map(x => x.Tags).Length(200).Not.Nullable();
        Map(x => x.Status);

        //References(x => x.Restaurant , "Restaurant").Not.Nullable().Index("IX_Arrivals_RestaurantId");
        References(x => x.Booking , "Booking").Not.Nullable().Not.LazyLoad().Index("IX_Arrivals_BookingId");
        References(x => x.ArrivalTable , "ArrivalTable").Not.LazyLoad().Cascade.Merge();
    }
}
