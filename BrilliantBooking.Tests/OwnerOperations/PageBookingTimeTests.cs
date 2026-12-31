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
using Data.VO.Restaurant;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Components;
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
                Type = UserVO.UserType.Client,
                Customer = new CustomerVO()
            }
        };

        Services.AddSingleton<IHttpContextAccessor>(httpContextAccessor);
        Services.AddSingleton<SessionService>();
        Services.AddSingleton<NHibernateSessionScope>();
        Services.AddSingleton<LoadingService>();
        Services.AddSingleton(_messageBox.Object);
        Renderer.SetRendererInfo(new RendererInfo("Server", true));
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
        Assert.Equal("Unavailable", overlap.Reason);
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
        Assert.Contains("Home", cut.Markup);
        Assert.DoesNotContain("Cancel booking", cut.Markup);
    }

    [Fact]
    public async Task ConfirmationSuccessState_HomeButton_NavigatesToExploreWithoutChangingBooking()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            Step = 4,
            GuestCount = 2,
            BookingConfirmed = true,
            ConfirmationCode = "#TBL-0043-CPT",
            Status = BookingVO.BookingStatus.Active,
            BookingTable = new TableVO
            {
                Id = Guid.NewGuid(),
                Name = "Window 3",
                GuestCount = 2
            },
            Restaurant = new Data.VO.Restaurant.RestaurantVO
            {
                Id = Guid.NewGuid(),
                Name = "Venue B"
            }
        };
        booking.SetFromDateTimeLocalWithOneHourDuration(
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Unspecified));
        typeof(PageBooking)
            .GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, booking);
        cut.Render();

        var homeButton = cut.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Home");

        await cut.InvokeAsync(() => homeButton.Click());

        Assert.Equal("/Explore", new Uri(cut.Instance.NavigationManager.Uri).AbsolutePath);
        Assert.True(booking.BookingConfirmed);
        Assert.Equal(BookingVO.BookingStatus.Active, booking.Status);
        Assert.NotNull(booking.BookingTable);
    }

    [Fact]
    public void ReservationPage_ShowsAllSectionsAndLiveSummaryTogether()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 4,
            Reference = "DINNER",
            Customer = new CustomerVO { Name = "Alex Guest", Phone = "123456", Email = "alex@example.test" },
            Restaurant = new Data.VO.Restaurant.RestaurantVO { Name = "Venue A" },
            BookingTable = new TableVO { Name = "Window 4", GuestCount = 4, Status = TableVO.TableStatus.Selected }
        };
        booking.SetFromDateTimeLocalWithDuration(new DateTime(2099, 1, 4, 18, 30, 0), TimeSpan.FromMinutes(90));
        typeof(PageBooking).GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, booking);
        cut.Render();

        Assert.Contains("When are you joining us?", cut.Markup);
        Assert.Contains("Choose your table", cut.Markup);
        Assert.Contains("Almost there", cut.Markup);
        Assert.Contains("Venue A", cut.Markup);
        Assert.Contains("Window 4", cut.Markup);
        Assert.Contains("18:30", cut.Markup);
        Assert.Contains("20:00", cut.Markup);
        Assert.Contains("1 hr 30 min", cut.Markup);
        Assert.Contains("Alex Guest", cut.Markup);
        Assert.Contains("alex@example.test", cut.Markup);
        Assert.Equal("DINNER", cut.Find("#booking-reference").GetAttribute("value"));
    }

    [Fact]
    public async Task AvailabilityUpdate_WhileAnotherUpdateIsRunning_DoesNotApplyStaleChange()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        var update = typeof(PageBooking).GetMethod("RunAvailabilityUpdateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondApplied = false;

        var first = (Task)update.Invoke(cut.Instance, new object[] { (Func<Task>)(() => completion.Task) })!;
        var second = (Task)update.Invoke(cut.Instance, new object[]
        {
            (Func<Task>)(() => { secondApplied = true; return Task.CompletedTask; })
        })!;
        await second;
        Assert.False(secondApplied);

        completion.SetResult();
        await first;
        Assert.True((bool)typeof(PageBooking).GetField("_availabilityReady", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(cut.Instance)!);
    }

    [Fact]
    public async Task AvailabilityUpdate_FailureClearsSelectionAndDisablesAvailability()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        var booking = new BookingVO { BookingTable = new TableVO { Name = "Window 4", GuestCount = 4 } };
        typeof(PageBooking).GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, booking);
        var update = typeof(PageBooking).GetMethod("RunAvailabilityUpdateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var task = (Task)update.Invoke(cut.Instance, new object[]
        {
            (Func<Task>)(() => Task.FromException(new InvalidOperationException("Availability failed")))
        })!;
        await task;

        Assert.Null(booking.BookingTable);
        Assert.False((bool)typeof(PageBooking).GetField("_availabilityReady", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(cut.Instance)!);
        _messageBox.Verify(x => x.ShowException(It.Is<Exception>(ex => ex.Message == "Availability failed"), "Error"), Times.Once);
        cut.Render();
        Assert.Contains("Availability could not be loaded.", cut.Markup);
        Assert.Contains("Retry availability", cut.Markup);
    }

    [Fact]
    public async Task SelectPartySize_ExceedsSelectedTableCapacity_ClearsSelection()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            GuestCount = 2,
            BookingTable = new TableVO { Name = "Small table", GuestCount = 2 }
        };
        typeof(PageBooking).GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, booking);

        await cut.InvokeAsync(() => cut.Instance.SelectPartySize(3));

        Assert.Equal(3, booking.GuestCount);
        Assert.Null(booking.BookingTable);
    }

    [Fact]
    public void FloorPlan_UsesLiveTableCapacityAndReservationStatus()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        var floor = new FloorVO { Name = "Dining room" };
        floor.TableList.Add(new TableVO { Name = "Small", GuestCount = 2, Status = TableVO.TableStatus.Available });
        floor.TableList.Add(new TableVO { Name = "Booked", GuestCount = 4, Status = TableVO.TableStatus.Reserved });
        floor.TableList.Add(new TableVO { Name = "Open", GuestCount = 4, Status = TableVO.TableStatus.Available });
        var restaurant = new Data.VO.Restaurant.RestaurantVO { Name = "Venue A" };
        restaurant.FloorList.Add(floor);
        var booking = new BookingVO { TimeZoneInfo = TimeZoneInfo.Utc, GuestCount = 4, Restaurant = restaurant };
        booking.SetFromDateTimeLocalWithOneHourDuration(new DateTime(2099, 1, 4, 18, 30, 0));
        typeof(PageBooking).GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, booking);
        typeof(PageBooking).GetField("_isLoadingBooking", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, false);
        typeof(PageBooking).GetField("_availabilityReady", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, true);
        typeof(PageBooking).GetField("_diningTimeSlots", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance,
            new[] { new PageBooking.DiningTimeSlot(new TimeOnly(18, 30), new DateTime(2099, 1, 4, 19, 30, 0), TimeSpan.FromHours(1), true, "Available") });
        cut.Render();

        Assert.True(cut.Find("button[aria-label='Small, 2 seats, Too small']").HasAttribute("disabled"));
        Assert.True(cut.Find("button[aria-label='Booked, 4 seats, Reserved']").HasAttribute("disabled"));
        Assert.False(cut.Find("button[aria-label='Open, 4 seats, Available']").HasAttribute("disabled"));
        Assert.Contains("Dining room", cut.Markup);
    }

    [Fact]
    public void AvailabilityInProgress_DisablesInputsAndConfirmation()
    {
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        typeof(PageBooking).GetField("_isUpdatingAvailability", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, true);
        cut.Render();

        Assert.True(cut.Find("#booking-mobile-date").Closest("fieldset")!.HasAttribute("disabled"));
        Assert.True(cut.Find("button.reservation-primary").HasAttribute("disabled"));
        Assert.Contains("Checking availability", cut.Markup);
    }

    [Fact]
    public void StaffRequest_ClientIsDeniedInsteadOfFallingBackToGuestBooking()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/Booking/New?qStaff=1&qR={Guid.NewGuid()}");
        var cut = RenderComponent<PageBooking>(parameters => parameters
            .Add(page => page.Id, "New"));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Staff booking unavailable", cut.Markup);
            Assert.Contains("Back to dashboard", cut.Markup);
            Assert.Empty(cut.FindAll("#booking-guest-name"));
        });
    }

    [Fact]
    public void VerifiedStaffBooking_ShowsGuestInputsAndDashboardReturn()
    {
        var ownerId = Guid.NewGuid();
        var restaurantId = Guid.NewGuid();
        UserSessionManager.UserSessionList[_userKey].CurrentUser = new UserVO
        {
            Id = _userKey,
            Type = UserVO.UserType.Owner,
            Owner = new RestaurantOwnerVO { Id = ownerId },
            Customer = new CustomerVO { Name = "Owner" }
        };
        Services.GetRequiredService<NavigationManager>().NavigateTo("/Booking/New?qStaff=1");
        var cut = RenderComponent<PageBooking>(parameters => parameters.Add(page => page.Id, "New"));
        var booking = new BookingVO
        {
            TimeZoneInfo = TimeZoneInfo.Utc,
            GuestCount = 2,
            Customer = new CustomerVO(),
            Restaurant = new RestaurantVO { Id = restaurantId, Name = "Venue A" }
        };
        booking.SetFromDateTimeLocalWithOneHourDuration(new DateTime(2099, 1, 4, 18, 30, 0));
        var type = typeof(PageBooking);
        type.GetField("Booking", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, booking);
        type.GetField("_restaurantId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, restaurantId);
        type.GetField("_staffUserId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, _userKey);
        type.GetField("_staffOwnerId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, ownerId);
        type.GetField("_staffRestaurantId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, restaurantId);
        cut.Render();

        Assert.NotEmpty(cut.FindAll("#booking-guest-name"));
        Assert.DoesNotContain("Sign in instead", cut.Markup);
        Assert.Contains(cut.FindAll("a"), link => link.GetAttribute("href") == "/Owner/Dashboard");
        booking.BookingConfirmed = true;
        cut.Render();
        Assert.Contains("Booking created", cut.Markup);
        Assert.Contains(cut.FindAll("a"), link => link.TextContent.Trim() == "Back to dashboard"
            && link.GetAttribute("href") == "/Owner/Dashboard");
        Assert.DoesNotContain("Add to calendar", cut.Markup);

        type.GetField("_restaurantId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cut.Instance, Guid.NewGuid());
        cut.Render();
        Assert.Empty(cut.FindAll("#booking-guest-name"));
        Assert.DoesNotContain("Booking created", cut.Markup);
    }
}
