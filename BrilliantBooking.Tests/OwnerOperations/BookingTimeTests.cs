using Data.VO.Booking;
using Business;
using Data.Common;
using Data.DAO;
using Data.Exceptions;
using Data.Managers;
using Data.VO;
using Data.VO.Customer;
using Microsoft.AspNetCore.Http;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class BookingTimeTests
{
    [Fact]
    public void SetFromDateTimeLocalWithDuration_90Minutes_SetsExactWindow()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        var start = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified);

        booking.SetFromDateTimeLocalWithDuration(start, TimeSpan.FromMinutes(90));

        Assert.Equal(new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            booking.FromDateTimeUTC);
        Assert.Equal(new DateTime(2026, 12, 14, 20, 0, 0, DateTimeKind.Utc),
            booking.ToDateTimeUTC);
        Assert.Equal(start, booking.FromDateTimeLocal);
        Assert.Equal(new DateTime(2026, 12, 14, 20, 0, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(TimeSpan.FromMinutes(90),
            booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

    [Fact]
    public void SetFromDateTimeLocalWithDuration_29MinutesEnding2359_PreservesExactEnd()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };

        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 23, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(29));

        Assert.Equal(new DateTime(2026, 12, 14, 23, 59, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(new TimeSpan(23, 59, 0), booking.ToTime);
        Assert.Equal(TimeSpan.FromMinutes(29),
            booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    public void SetFromDateTimeLocalWithDuration_NonPositiveDuration_DefaultsTo60Minutes(
        int durationMinutes)
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };

        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(durationMinutes));

        Assert.Equal(new DateTime(2026, 12, 14, 19, 30, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(TimeSpan.FromHours(1),
            booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

    [Fact]
    public void SetToDateTimeLocalAndEnsureAfterFrom_2359Completion_PreservesManualEndAndOneHourStartContract()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 23, 30, 0, DateTimeKind.Unspecified));

        booking.SetToDateTimeLocalAndEnsureAfterFrom(
            new DateTime(2026, 12, 14, 23, 59, 0, DateTimeKind.Unspecified));

        Assert.Equal(new DateTime(2026, 12, 14, 23, 59, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(new TimeSpan(23, 59, 0), booking.ToTime);
        Assert.Equal(TimeSpan.FromMinutes(29), booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

    [Fact]
    public void SetFromDateTimeLocalWithOneHourDuration_2359Start_RollsTo0059WithoutHalfHourRounding()
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        var start = new DateTime(2026, 12, 14, 23, 59, 0, DateTimeKind.Unspecified);

        booking.SetFromDateTimeLocalWithOneHourDuration(start);

        Assert.Equal(start, booking.FromDateTimeLocal);
        Assert.Equal(new DateTime(2026, 12, 15, 0, 59, 0),
            booking.ToDateTimeLocal);
        Assert.Equal(TimeSpan.FromHours(1), booking.ToDateTimeUTC - booking.FromDateTimeUTC);
    }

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

    [Fact]
    public async Task ValidateTap_PastStartTimeForClient_RejectsPastSlot()
    {
        Guid userKey = Guid.NewGuid();
        var httpContext = new DefaultHttpContext();
        httpContext.Items[NameKeys.UserSessionKey] = userKey;
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var oldAccessor = new HttpContextAccessor();
        UserSessionManager.SetHttpContextAccessor(accessor);
        UserSessionManager.UserSessionList[userKey] = new UserSession
        {
            CurrentUser = new UserVO
            {
                Id = userKey,
                Type = UserVO.UserType.Client,
                Customer = new CustomerVO()
            }
        };

        try
        {
            var booking = new BookingVO
            {
                TimeZoneInfo = TimeZoneInfo.Utc,
                GuestCount = 2,
                FromDateTimeUTC = DateTime.UtcNow.AddMinutes(-10),
                ToDateTimeUTC = DateTime.UtcNow.AddMinutes(50)
            };
            var sut = new BookingBE(new BookingDAO());

            var exception = await Assert.ThrowsAsync<AppException>(
                () => sut.ValidateTap(1, booking));

            Assert.Equal(ErrorCode.InvalidValue, exception.ErrorCode);
        }
        finally
        {
            UserSessionManager.UserSessionList.Remove(userKey);
            UserSessionManager.SetHttpContextAccessor(oldAccessor);
        }
    }

    [Fact]
    public async Task ValidateTap_FutureStartTimeForClient_AcceptsFutureSlot()
    {
        Guid userKey = Guid.NewGuid();
        var httpContext = new DefaultHttpContext();
        httpContext.Items[NameKeys.UserSessionKey] = userKey;
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var oldAccessor = new HttpContextAccessor();
        UserSessionManager.SetHttpContextAccessor(accessor);
        UserSessionManager.UserSessionList[userKey] = new UserSession
        {
            CurrentUser = new UserVO
            {
                Id = userKey,
                Type = UserVO.UserType.Client,
                Customer = new CustomerVO()
            }
        };

        try
        {
            var booking = new BookingVO
            {
                TimeZoneInfo = TimeZoneInfo.Utc,
                GuestCount = 2,
                FromDateTimeUTC = DateTime.UtcNow.AddMinutes(30),
                ToDateTimeUTC = DateTime.UtcNow.AddMinutes(90)
            };
            var sut = new BookingBE(new BookingDAO());

            await sut.ValidateTap(1, booking);
        }
        finally
        {
            UserSessionManager.UserSessionList.Remove(userKey);
            UserSessionManager.SetHttpContextAccessor(oldAccessor);
        }
    }

    [Theory]
    [InlineData(60)]
    [InlineData(90)]
    public async Task ValidateTap_PositiveDiningDuration_IsAccepted(int durationMinutes)
    {
        Guid userKey = Guid.NewGuid();
        var httpContext = new DefaultHttpContext();
        httpContext.Items[NameKeys.UserSessionKey] = userKey;
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var oldAccessor = new HttpContextAccessor();
        UserSessionManager.SetHttpContextAccessor(accessor);
        UserSessionManager.UserSessionList[userKey] = new UserSession
        {
            CurrentUser = new UserVO
            {
                Id = userKey,
                Type = UserVO.UserType.Client,
                Customer = new CustomerVO()
            }
        };

        try
        {
            var booking = new BookingVO
            {
                TimeZoneInfo = TimeZoneInfo.Utc,
                GuestCount = 2
            };
            booking.SetFromDateTimeLocalWithDuration(
                DateTime.UtcNow.AddHours(2),
                TimeSpan.FromMinutes(durationMinutes));
            var sut = new BookingBE(new BookingDAO());

            await sut.ValidateTap(1, booking);
        }
        finally
        {
            UserSessionManager.UserSessionList.Remove(userKey);
            UserSessionManager.SetHttpContextAccessor(oldAccessor);
        }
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
