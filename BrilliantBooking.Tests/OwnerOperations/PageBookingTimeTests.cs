using System.Reflection;
using Bunit;
using BrilliantBooking.Components.Pages;
using BrilliantBooking.Services;
using Data.Common;
using Data.Managers;
using Data.Services;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class PageBookingTimeTests : TestContext
{
    private readonly Guid _userKey = Guid.NewGuid();
    private readonly Mock<IMessageBoxService> _messageBox;

    public PageBookingTimeTests()
    {
        _messageBox = new Mock<IMessageBoxService>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.Setup<string>("timeZoneHelper.getTimeZone", _ => true).SetResult("UTC");

        var httpContext = new DefaultHttpContext();
        var httpContextAccessor = new HttpContextAccessor { HttpContext = httpContext };
        UserSessionManager.SetHttpContextAccessor(httpContextAccessor);
        httpContext.Items[NameKeys.UserSessionKey] = _userKey;
        UserSessionManager.UserSessionList[_userKey] = new UserSession
        {
            CurrentUser = new UserVO
            {
                Id = _userKey,
                Customer = new CustomerVO()
            }
        };

        Services.AddSingleton<IHttpContextAccessor>(httpContextAccessor);
        Services.AddSingleton<SessionService>();
        Services.AddSingleton<NHibernateSessionScope>();
        Services.AddSingleton<LoadingService>();
        Services.AddSingleton(_messageBox.Object);
    }

    [Fact]
    public void DiningWindowInputs_90MinuteWindow_ShowFromAndToValues()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 2,
            Step = 1
        };
        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(90));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("18:30", cut.Find("#booking-from-time").GetAttribute("value"));
            Assert.Equal("20:00", cut.Find("#booking-to-time").GetAttribute("value"));
            Assert.Contains("60 minutes is the default", cut.Markup);
            Assert.Contains("18:30", cut.Markup);
            Assert.Contains("20:00", cut.Markup);
        });
    }

    [Fact]
    public void OnToTimeChanged_EndEqualToStart_ShowsWarningAndKeepsWindow()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 2,
            Step = 1
        };
        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(90));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.Render();

        cut.Find("#booking-to-time").Change("18:30");

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(new DateTime(2026, 12, 14, 20, 0, 0),
                booking.ToDateTimeLocal);
            Assert.Equal("20:00", cut.Find("#booking-to-time").GetAttribute("value"));
            _messageBox.Verify(
                x => x.ShowWarning(
                    It.Is<string>(message => message.Contains("end time")),
                    "Warning"),
                Times.Once);
        });
    }

    [Fact]
    public void OnToTimeChanged_EndBeforeStart_ShowsWarningAndKeepsWindow()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 2,
            Step = 1
        };
        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(90));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.Render();

        cut.Find("#booking-to-time").Change("18:00");

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(new DateTime(2026, 12, 14, 20, 0, 0),
                booking.ToDateTimeLocal);
            Assert.Equal("20:00", cut.Find("#booking-to-time").GetAttribute("value"));
            _messageBox.Verify(
                x => x.ShowWarning(
                    It.Is<string>(message => message.Contains("end time")),
                    "Warning"),
                Times.Once);
        });
    }

    [Theory]
    [InlineData(60, "1 hour")]
    [InlineData(90, "1 hr 30 min")]
    public void FormatBookingDuration_CustomAndDefaultDuration_ShowsReadableReviewLabel(
        int durationMinutes,
        string expected)
    {
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc };
        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(durationMinutes));

        Assert.Equal(expected, PageBooking.FormatBookingDuration(booking));
    }

    [Fact]
    public void BuildDiningTimeSlots_90MinuteWindow_MarksOverlapAndOutsideHoursUnavailable()
    {
        var restaurant = new Data.VO.Restaurant.RestaurantVO
        {
            Id = Guid.NewGuid(),
            Name = "Venue A",
            OpeningHourList =
            {
                new Data.VO.Restaurant.RestaurantHourVO
                {
                    Day = DayOfWeek.Monday,
                    OpenTime = new TimeOnly(10, 0),
                    CloseTime = new TimeOnly(22, 0)
                }
            }
        };
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 2,
            Restaurant = restaurant
        };
        var start = new DateTime(2099, 1, 4, 18, 30, 0, DateTimeKind.Unspecified);
        booking.SetFromDateTimeLocalWithDuration(start, TimeSpan.FromMinutes(90));

        var slots = PageBooking.BuildDiningTimeSlots(
            booking,
            new[] { new TimeSpan(20, 30, 0) },
            TimeZoneInfo.Utc,
            new DateTime(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc),
            TimeSpan.FromMinutes(90));

        var overlap = Assert.Single(slots, slot => slot.Start == new TimeOnly(18, 30));
        Assert.False(overlap.IsAvailable);
        Assert.Equal("Reserved", overlap.Reason);
        Assert.Contains(slots, slot =>
            slot.Start == new TimeOnly(20, 30)
            && slot.IsAvailable
            && slot.Duration == TimeSpan.FromMinutes(90));
        Assert.DoesNotContain(slots, slot => slot.Start == new TimeOnly(21, 30));
    }

    [Theory]
    [InlineData("20:30")]
    [InlineData("20:30:00")]
    public void FromTimeChange_UpdatesToTimeInput(string fromValue)
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));

        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 2
        };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified));

        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);

        cut.SetParametersAndRender(parameters => parameters
            .Add(page => page.Id, "New"));

        cut.Find("#booking-from-time").Change(fromValue);

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("20:30", cut.Find("#booking-from-time").GetAttribute("value"));
            Assert.Equal("21:30", cut.Find("#booking-to-time").GetAttribute("value"));
        });
    }

    [Fact]
    public void GetShortcutDate_TodayOffset_UsesBrowserLocalToday()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        cut.Instance.TimeZoneInfo = TimeZoneInfo.Utc;

        var result = typeof(PageBooking)
            .GetMethod("GetShortcutDate", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(cut.Instance, new object[] { 0 });

        var expected = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            TimeZoneInfo.Utc).Date;
        Assert.Equal(expected, Assert.IsType<DateTime>(result).Date);
    }

    [Fact]
    public void CanSelectTable_BelowCapacityAndAvailable_IsUnavailable()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 5
        };
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);

        var smallTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Table 2",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };

        var canSelect = typeof(PageBooking)
            .GetMethod("CanSelectTable", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(cut.Instance, new object[] { smallTable });

        Assert.False(Assert.IsType<bool>(canSelect));
    }

    [Fact]
    public void CanSelectTable_WithinCapacityAndAvailable_IsSelectable()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 4
        };
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);

        var compatibleTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Table 4",
            GuestCount = 4,
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };

        var canSelect = typeof(PageBooking)
            .GetMethod("CanSelectTable", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(cut.Instance, new object[] { compatibleTable });

        Assert.True(Assert.IsType<bool>(canSelect));
    }

    [Fact]
    public async Task ConfirmBooking_WhenSubmissionAlreadyInFlight_IsGuardedFromSecondPersistence()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Table 4",
            GuestCount = 4,
            Status = TableVO.TableStatus.Available
        };
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 4,
            BookingTable = table,
            BookingConfirmed = false
        };
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        typeof(PageBooking)
            .GetField("_isSubmitting", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, true);

        var confirm = typeof(PageBooking)
            .GetMethod("ConfirmBooking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(cut.Instance, null);

        if (confirm is Task confirmTask)
        {
            await confirmTask;
        }
        Assert.False(booking.BookingConfirmed);
        Assert.True((bool)typeof(PageBooking)
            .GetField("_isSubmitting", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(cut.Instance)!);
    }

    [Fact]
    public void ConfirmationReviewState_ShowsTableDateTimeGuestsAndReferenceCode()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Window 4",
            GuestCount = 4,
            Status = TableVO.TableStatus.Selected
        };
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            Step = 4,
            GuestCount = 4,
            Reference = "TEAM-DINNER",
            BookingConfirmed = false,
            BookingTable = table,
            Restaurant = new Data.VO.Restaurant.RestaurantVO
            {
                Id = Guid.NewGuid(),
                Name = "Venue A"
            }
        };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Window 4", cut.Markup);
            Assert.Contains("14 Dec 2026", cut.Markup);
            Assert.Contains("18:30", cut.Markup);
            Assert.Contains("19:30", cut.Markup);
            Assert.Contains("4 guests", cut.Markup);
            Assert.Contains("TEAM-DINNER", cut.Markup);
            Assert.Contains("1 hour", cut.Markup);
        });
    }

    [Fact]
    public void ConfirmationReviewState_90MinuteWindow_ShowsDynamicDuration()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            Step = 4,
            GuestCount = 2,
            Reference = "CUSTOM-DURATION",
            BookingConfirmed = false,
            BookingTable = new TableVO
            {
                Id = Guid.NewGuid(),
                Name = "Window 4",
                GuestCount = 4
            },
            Restaurant = new Data.VO.Restaurant.RestaurantVO
            {
                Id = Guid.NewGuid(),
                Name = "Venue A"
            }
        };
        booking.SetFromDateTimeLocalWithDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified),
            TimeSpan.FromMinutes(90));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.Render();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("18:30", cut.Markup);
            Assert.Contains("20:00", cut.Markup);
            Assert.Contains("1 hr 30 min", cut.Markup);
        });
    }

    [Fact]
    public void ConfirmationSuccessState_WithConfirmedBooking_ShowsReferenceCode()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            Step = 4,
            GuestCount = 4,
            BookingConfirmed = true,
            ConfirmationCode = "#TBL-0042-CPT",
            BookingTable = new TableVO
            {
                Id = Guid.NewGuid(),
                Name = "Window 4",
                GuestCount = 4
            },
            Restaurant = new Data.VO.Restaurant.RestaurantVO
            {
                Id = Guid.NewGuid(),
                Name = "Venue A"
            }
        };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.SetParametersAndRender(parameters => parameters
            .Add(page => page.Id, "New"));

        Assert.Contains("Reservation Confirmed", cut.Markup);
        Assert.Contains("#TBL-0042-CPT", cut.Markup);
    }
}
