using Data.VO.Booking;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class BookingTimeTests
{
    [Fact]
    public void SetFromDateTimeLocalWithOneHourDuration_Utc_SetsLegacyAndUtcFields()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        var from = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified);

        booking.SetFromDateTimeLocalWithOneHourDuration(from);

        Assert.Equal(new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            booking.FromDateTimeUTC);
        Assert.Equal(new DateTime(2026, 12, 14, 19, 30, 0, DateTimeKind.Utc),
            booking.ToDateTimeUTC);
        Assert.Equal(from, booking.FromDateTimeLocal);
        Assert.Equal(from.AddHours(1), booking.ToDateTimeLocal);
        Assert.Equal(new DateOnly(2026, 12, 14), booking.Date);
        Assert.Equal(new TimeSpan(18, 30, 0), booking.FromTime);
        Assert.Equal(new TimeSpan(19, 30, 0), booking.ToTime);
        Assert.Equal(new TimeSpan(18, 30, 0), booking.Time);
    }

    [Fact]
    public void SetFromDateTimeLocalWithOneHourDuration_From2330_RollsEndToNextDay()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };

        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 23, 30, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2026, 12, 15, 00, 30, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(TimeSpan.FromHours(1), booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

    [Fact]
    public void SetToDateTimeLocalAndEnsureAfterFrom_AllowsManualEndTimeAfterStart()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified));

        booking.SetToDateTimeLocalAndEnsureAfterFrom(
            new DateTime(2026, 12, 14, 20, 30, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2026, 12, 14, 20, 30, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(TimeSpan.FromHours(2), booking.ToDateTimeUTC - booking.FromDateTimeUTC);
        Assert.Equal(new TimeSpan(20, 30, 0), booking.ToTime);
    }

    [Fact]
    public void SetToDateTimeLocalAndEnsureAfterFrom_CrossMidnightManualEnd_IsPreserved()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 23, 30, 0, DateTimeKind.Unspecified));

        booking.SetToDateTimeLocalAndEnsureAfterFrom(
            new DateTime(2026, 12, 15, 0, 30, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2026, 12, 15, 0, 30, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(TimeSpan.FromHours(1), booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

    [Theory]
    [InlineData(18, 30)]
    [InlineData(18, 0)]
    public void SetToDateTimeLocalAndEnsureAfterFrom_EndAtOrBeforeStart_ResetsToOneHourLater(
        int toHour,
        int toMinute)
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified));

        booking.SetToDateTimeLocalAndEnsureAfterFrom(
            new DateTime(2026, 12, 14, toHour, toMinute, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2026, 12, 14, 19, 30, 0),
            booking.ToDateTimeLocal);
    }

    [Fact]
    public void SetFromDateTimeLocalWithOneHourDuration_SpringForward_UsesElapsedOneHour()
    {
        TimeZoneInfo zone = ResolveTimeZone(
            "America/New_York",
            "Eastern Standard Time");
        var booking = new BookingVO { TimeZoneInfo = zone };

        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 3, 8, 1, 30, 0, DateTimeKind.Unspecified));

        Assert.Equal(TimeSpan.FromHours(1), booking.ToDateTimeUTC - booking.FromDateTimeUTC);
        Assert.Equal(new DateTime(2026, 3, 8, 1, 30, 0),
            booking.FromDateTimeLocal);
        Assert.Equal(new DateTime(2026, 3, 8, 3, 30, 0),
            booking.ToDateTimeLocal);
    }

    [Fact]
    public void TimeZoneInfoAssignment_SyncsLegacyFieldsFromUtc()
    {
        var booking = new BookingVO
        {
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 30, 0, DateTimeKind.Utc)
        };

        booking.TimeZoneInfo = TimeZoneInfo.Utc;

        Assert.Equal(new DateOnly(2026, 12, 14), booking.Date);
        Assert.Equal(new TimeSpan(18, 30, 0), booking.FromTime);
        Assert.Equal(new TimeSpan(20, 30, 0), booking.ToTime);
        Assert.Equal(new TimeSpan(18, 30, 0), booking.Time);
    }

    private static TimeZoneInfo ResolveTimeZone(params string[] ids)
    {
        foreach (string id in ids)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
        }

        throw new InvalidOperationException("No supported New York time zone ID is available.");
    }
}
