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
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class PageBookingTimeTests : TestContext
{
    private readonly Guid _userKey = Guid.NewGuid();

    public PageBookingTimeTests()
    {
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
        Services.AddSingleton(Mock.Of<IMessageBoxService>());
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
}
