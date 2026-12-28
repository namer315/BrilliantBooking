using Data.Extensions;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;
using Microsoft.IdentityModel.Tokens;
using NHibernate.Loader.Custom;
using NHibernate.Type;

namespace Data.VO.Booking;

/// <summary>
/// Table reservation made by a customer.
/// Source: myBookings[] and bookingState in index4.html.
/// </summary>
public class BookingVO : EntityBaseWithCode
{
    //public int PartySize { get; set; } = 2
    public virtual string Reference { get; set; } = string.Empty;

    public virtual DateTime FromDateTimeUTC { get; set; }
    public virtual DateTime ToDateTimeUTC { get; set; }
    public virtual DateOnly Date { get; set; }
    public virtual TimeSpan Time { get; set; }
    public virtual TimeSpan FromTime { get; set; }
    public virtual TimeSpan ToTime { get; set; }

    #region UTC - Local
    /// <summary>
    /// Time zone used to interpret Date, FromTime and ToTime. Falls back to the server zone when not set.
    /// </summary>
    private TimeZoneInfo _timeZoneInfo = TimeZoneInfo.Local;
    public virtual TimeZoneInfo TimeZoneInfo
    {
        get => _timeZoneInfo;
        set
        {
            _timeZoneInfo = value ?? TimeZoneInfo.Local;
            SyncLegacyTimeFields();
        }
    }

    private DateTime? _fromDateTime = null;
    /// <summary>
    /// Date + FromTime in TimeZoneInfo. Setting it updates Date and FromTime.
    /// </summary>
    public virtual DateTime FromDateTimeLocal
    {
        //get => _fromDateTime ?? Date.UTCToLocal(FromTime , TimeZoneInfo); //  BuildDateTime(ToTime);
        get => TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(FromDateTimeUTC, DateTimeKind.Utc),
            TimeZoneInfo);
        set
        {
            FromDateTimeUTC = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
                TimeZoneInfo);
            SyncLegacyTimeFields();
            /*_fromDateTime = value;
            var converted = value.LocalToUTC(TimeZoneInfo);
            Date = value.ToUtcDateOnly();// ?? converted.Date;
            FromTime = converted.Time;*/
            //var converted = ConvertToBookingZone(value);
            //Date = DateOnly.FromDateTime(converted);
            //FromTime = converted.TimeOfDay;
        }
    }

    /// <summary>
    /// Date + ToTime in TimeZoneInfo. Setting it updates ToTime only.
    /// </summary>
    public virtual DateTime ToDateTimeLocal
    {
        //get => Date.UTCToLocal(ToTime, TimeZoneInfo);//  BuildDateTime(ToTime);
        get => TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(ToDateTimeUTC, DateTimeKind.Utc),
            TimeZoneInfo);
        set
        {
            ToDateTimeUTC = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
                TimeZoneInfo);
            SyncLegacyTimeFields();
            /*var converted = value.LocalToUTC(TimeZoneInfo);
            ToTime = converted.Time;*/
            //var converted = ConvertToBookingZone(value);
            //ToTime = converted.TimeOfDay;
        }
    }

    public virtual void SetFromDateTimeLocalWithOneHourDuration(DateTime fromDateTimeLocal)
    {
        SetFromDateTimeLocalWithDuration(fromDateTimeLocal , TimeSpan.FromHours(1));
    }

    public virtual void SetFromDateTimeLocalWithDuration(
        DateTime fromDateTimeLocal ,
        TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            duration = TimeSpan.FromHours(1);

        FromDateTimeLocal = DateTime.SpecifyKind(fromDateTimeLocal, DateTimeKind.Unspecified);
        ToDateTimeUTC = FromDateTimeUTC.Add(duration);
        SyncLegacyTimeFields();
    }

    public virtual void SetToDateTimeLocalAndEnsureAfterFrom(DateTime toDateTimeLocal)
    {
        ToDateTimeLocal = DateTime.SpecifyKind(toDateTimeLocal, DateTimeKind.Unspecified);
        if (ToDateTimeUTC <= FromDateTimeUTC)
        {
            ToDateTimeUTC = FromDateTimeUTC.AddHours(1);
        }

        SyncLegacyTimeFields();
    }

    private void SyncLegacyTimeFields()
    {
        if (FromDateTimeUTC != default)
        {
            DateTime fromLocal = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(FromDateTimeUTC, DateTimeKind.Utc),
                TimeZoneInfo);
            Date = DateOnly.FromDateTime(fromLocal);
            FromTime = fromLocal.TimeOfDay;
            Time = fromLocal.TimeOfDay;
        }

        if (ToDateTimeUTC != default)
        {
            DateTime toLocal = TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(ToDateTimeUTC, DateTimeKind.Utc),
                TimeZoneInfo);
            ToTime = toLocal.TimeOfDay;
        }
    }
    #endregion UTC - Local

    public virtual int GuestCount { get; set; }
    //public virtual string TableName { get; set; } = string.Empty;
    public virtual BookingStatus Status { get; set; } = BookingStatus.Active;
    public virtual string Occasion { get; set; } = string.Empty;
    //public virtual string Dietary { get; set; } = string.Empty;

    public virtual HashSet<string> Dietary { get; } = new();
    public virtual string DietaryRequirements { get; set; } = string.Empty;
    /// <summary>
    /// read-only
    /// </summary>
    public virtual int Step { get; set; } = 1;
    public virtual string Note { get; set; }
    public virtual bool BookingConfirmed { get; set; } = false;
    public virtual string ConfirmationCode { get; set; } = string.Empty;

    public virtual RestaurantVO Restaurant { get; set; } = null!;
    public virtual CustomerVO Customer { get; set; } = null!;
    public virtual TableVO BookingTable { get; set; }
    public virtual ArrivalVO Arrival { get; set; }

    public enum BookingStatus
    {
        //Booked,
        Active,
        CheckedIn,        // Customer has arrived or service has started
        Completed,
        Past,
        Cancelled
    }
    /*public enum BookingStatus
    {
        Unknown = 0,

        Pending = 1,          // Created, waiting for customer confirmation/payment
        PendingPayment = 2,   // Awaiting payment
        Confirmed = 3,        // Payment received / booking accepted
        CheckedIn = 4,        // Customer has arrived or service has started
        InProgress = 5,       // Booking/service is currently active
        Completed = 6,        // Service finished successfully
        NoShow = 7,           // Customer did not arrive
        CancelledByCustomer = 8,
        CancelledByProvider = 9,
        Rejected = 10,        // Provider declined the booking request
        Expired = 11,         // Request/payment window expired
        Rescheduled = 12,     // Booking moved to another date/time
        Refunded = 13,        // Optional: use only if refund is part of booking status
        Failed = 14           // Payment failed, system error, etc.
    }*/

}

public class BookingMap : EntityBaseWithIdCodeMapping<BookingVO>
{
    public BookingMap()
    {
        Map(x => x.Reference).Length(int.MaxValue);
        //Map(x => x.Date).Not.Nullable();
        Map(x => x.FromDateTimeUTC).Index("IX_Bookings_FromDateTimeUTC");
        Map(x => x.ToDateTimeUTC).Index("IX_Bookings_ToDateTimeUTC");
        //Map(x => x.FromTime).Not.Nullable();
        //Map(x => x.ToTime).Not.Nullable();
        Map(x => x.GuestCount).Not.Nullable();
        Map(x => x.Status)
            .CustomType<EnumStringType<BookingVO.BookingStatus>>()
            .Length(50)
            .Not.Nullable()
            .Index("IX_Bookings_Status");

        Map(x => x.Occasion).Length(100).Not.Nullable();
        Map(x => x.DietaryRequirements).Length(1000).Nullable();
        Map(x => x.Note);
        Map(x => x.BookingConfirmed).Not.Nullable();
        Map(x => x.ConfirmationCode).Length(100).Nullable();

        References(x => x.Restaurant, "Restaurant").Not.Nullable().Not.LazyLoad().Index("IX_Bookings_RestaurantId");
        References(x => x.Customer , "Customer").Not.Nullable().Not.LazyLoad().Index("IX_Bookings_CustomerId");
        References(x => x.BookingTable , "BookingTable").Not.LazyLoad().Cascade.None();
        References(x => x.Arrival , "Arrival").Not.LazyLoad().Cascade.Merge();
    }
}
