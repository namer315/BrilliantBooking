using Bunit;
using Business;
using BrilliantBooking.Components.Pages.Owner;
using BrilliantBooking.Services;
using Data.DTO;
using Data.Exceptions;
using Data.Services;
using Data.Search;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;
using System.Reflection;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class PageDashboardTests : TestContext
{
    private readonly Mock<IDashboardFDM> _fdm = new();
    private readonly Mock<IMessageBoxService> _messageBox = new();

    public PageDashboardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.Setup<string>("timeZoneHelper.getTimeZone", _ => true).SetResult("UTC");

        Services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor());
        Services.AddSingleton<SessionService>();
        Services.AddSingleton<NHibernateSessionScope>();
        Services.AddSingleton<LoadingService>();
        Services.AddSingleton(_messageBox.Object);
        Services.AddSingleton(_fdm.Object);
    }

    [Fact]
    public void VenueChange_ReloadsVenueSpecificDashboardDataAndRefreshesFloorSelection()
    {
        var venueA = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var venueB = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue B" };
        var floorA = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Floor A",
            Restaurant = venueA,
            TableList = new List<TableVO>
            {
                new() { Id = Guid.NewGuid(), Name = "A1", Capacity = 2 }
            }
        };
        var floorB = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Floor B",
            Restaurant = venueB,
            TableList = new List<TableVO>
            {
                new() { Id = Guid.NewGuid(), Name = "B1", Capacity = 4 }
            }
        };
        var bookings = new List<BookingVO>();
        var arrivals = new List<ArrivalVO>();
        RestaurantVO? lastFloorRestaurant = null;
        BookingSH? lastBookingSearch = null;

        _fdm.Setup(fdm => fdm.GetResturantList()).ReturnsAsync(new List<RestaurantVO> { venueA, venueB });
        _fdm.Setup(fdm => fdm.GetFloorListBy(It.IsAny<RestaurantVO>()))
            .Callback<RestaurantVO>(restaurant => lastFloorRestaurant = restaurant)
            .ReturnsAsync((RestaurantVO restaurant) => restaurant.Id == venueB.Id
                ? new List<FloorVO> { floorB }
                : new List<FloorVO> { floorA });
        _fdm.Setup(fdm => fdm.GetBookingList(It.IsAny<BookingSH>()))
            .Callback<BookingSH>(search => lastBookingSearch = search)
            .ReturnsAsync(bookings);
        _fdm.Setup(fdm => fdm.GetArrivalList(It.IsAny<RestaurantVO>()))
            .ReturnsAsync(arrivals);
        _fdm.Setup(fdm => fdm.GetBookingSummary(It.IsAny<IList<BookingVO>>(), It.IsAny<BookingSH>()))
            .ReturnsAsync(new BookingDashboardSummaryDTO());
        _fdm.Setup(fdm => fdm.GetOperationsVenuesAsync())
            .ReturnsAsync(new List<RestaurantVO> { venueA, venueB });
        _fdm.Setup(fdm => fdm.ProcessSite()).Returns(Task.CompletedTask);

        var cut = RenderComponent<PageDashboard>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Venue A", cut.Markup);
            Assert.Contains("Venue B", cut.Markup);
        });

        cut.Find("#venue-select").Change(venueB.Id.ToString());

        cut.WaitForAssertion(() =>
        {
            Assert.Same(venueB, lastFloorRestaurant);
            Assert.Same(venueB, lastBookingSearch?.Resturant);
            Assert.Contains("Floor B", cut.Markup);
            Assert.Contains(
                cut.FindAll(".floor-tab"),
                tab => tab.TextContent.Trim() == "Floor B" && tab.ClassList.Contains("active"));
        });

        var floorCallsBeforeRefresh = _fdm.Invocations.Count(
            invocation => invocation.Method.Name == nameof(IDashboardFDM.GetFloorListBy));
        cut.Find("button[aria-label='Refresh live map']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.True(
                _fdm.Invocations.Count(
                    invocation => invocation.Method.Name == nameof(IDashboardFDM.GetFloorListBy)) > floorCallsBeforeRefresh);
            _fdm.Verify(fdm => fdm.GetOperationsVenuesAsync(), Times.AtLeastOnce);
        });
    }

    [Fact]
    public void BookingList_RendersBookingDetailsAndIndividualStatusActions()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO { Id = Guid.NewGuid(), Name = "Window 4", Capacity = 4 };
        var active = CreateBooking(
            "BB-200",
            "Active Guest",
            BookingVO.BookingStatus.Active,
            table,
            DateTime.UtcNow.AddHours(1));
        var cancelledFuture = CreateBooking(
            "BB-201",
            "Cancelled Guest",
            BookingVO.BookingStatus.Cancelled,
            table,
            DateTime.UtcNow.AddHours(3));
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO> { active, cancelledFuture },
            new List<ArrivalVO>());

        var cut = RenderComponent<PageDashboard>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("BB-200", cut.Markup);
            Assert.Contains("Active Guest", cut.Markup);
            Assert.Contains("Window 4", cut.Markup);
            Assert.Contains("BB-201", cut.Markup);
            Assert.Contains("Cancelled Guest", cut.Markup);
            Assert.Contains("Cancel", cut.Markup);
        });

        Assert.Contains(
            cut.FindAll("button")
                .Select(button => button.TextContent.Trim()),
            text => text == "Check in");
    }

    [Fact]
    public void ChangeBookingStatus_Success_ReloadsDashboardAfterStatusAction()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Capacity = 2 };
        var active = CreateBooking(
            "BB-300",
            "Guest",
            BookingVO.BookingStatus.Active,
            table,
            DateTime.UtcNow.AddHours(1));
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO> { active },
            new List<ArrivalVO>());

        BookingVO? changedBooking = null;
        BookingVO.BookingStatus changedStatus = default;
        _fdm.Setup(fdm => fdm.ChangeBookingStatus(It.IsAny<BookingVO>(), It.IsAny<BookingVO.BookingStatus>()))
            .Callback<BookingVO, BookingVO.BookingStatus>((booking, status) =>
            {
                changedBooking = booking;
                changedStatus = status;
            })
            .Returns(Task.CompletedTask);

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("BB-300", cut.Markup));

        var bookingSearchesBefore = _fdm.Invocations.Count(
            invocation => invocation.Method.Name == nameof(IDashboardFDM.GetBookingList));
        var cancelButton = cut.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Cancel");
        cancelButton.Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Same(active, changedBooking);
            Assert.Equal(BookingVO.BookingStatus.Cancelled, changedStatus);
            Assert.True(
                _fdm.Invocations.Count(
                    invocation => invocation.Method.Name == nameof(IDashboardFDM.GetBookingList)) > bookingSearchesBefore);
        });
    }

    [Fact]
    public void ChangeBookingStatus_Exception_RoutesStatusFailureToStatusFeedback()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Capacity = 2 };
        var active = CreateBooking(
            "BB-400",
            "Guest",
            BookingVO.BookingStatus.Active,
            table,
            DateTime.UtcNow.AddHours(1));
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO> { active },
            new List<ArrivalVO>());

        _fdm.Setup(fdm => fdm.ChangeBookingStatus(It.IsAny<BookingVO>(), It.IsAny<BookingVO.BookingStatus>()))
            .ThrowsAsync(new AppException(
                ErrorCode.BookingStatusChangeNotAllowed,
                BookingVO.BookingStatus.Active,
                BookingVO.BookingStatus.Cancelled));

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("BB-400", cut.Markup));

        cut.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Cancel")
            .Click();

        cut.WaitForAssertion(() =>
        {
            _messageBox.Verify(
                messageBox => messageBox.ShowException(
                    It.IsAny<Exception>(),
                    "Error"),
                Times.Once);
        });
    }

    [Fact]
    public void ApplyActiveBookingReservations_ActiveAtStartOrInterior_ReservesOnlyMatchingTable()
    {
        var now = new DateTime(2026, 12, 14, 18, 30, 0);
        var matchingAtStart = new TableVO { Id = Guid.NewGuid(), Name = "A", Status = TableVO.TableStatus.Available };
        var matchingInterior = new TableVO { Id = Guid.NewGuid(), Name = "B", Status = TableVO.TableStatus.Available };
        var matchingAtEnd = new TableVO { Id = Guid.NewGuid(), Name = "C", Status = TableVO.TableStatus.Available };
        var cancelledInterior = new TableVO { Id = Guid.NewGuid(), Name = "D", Status = TableVO.TableStatus.Available };

        var bookings = new List<BookingVO>
        {
            CreateLocalWindowBooking(
                matchingAtStart.Id,
                BookingVO.BookingStatus.Active,
                new DateOnly(2026, 12, 14),
                new TimeSpan(18, 30, 0),
                new TimeSpan(19, 30, 0)),
            CreateLocalWindowBooking(
                matchingInterior.Id,
                BookingVO.BookingStatus.Active,
                new DateOnly(2026, 12, 14),
                new TimeSpan(18, 0, 0),
                new TimeSpan(20, 0, 0)),
            CreateLocalWindowBooking(
                matchingAtEnd.Id,
                BookingVO.BookingStatus.Active,
                new DateOnly(2026, 12, 14),
                new TimeSpan(17, 30, 0),
                new TimeSpan(18, 30, 0)),
            CreateLocalWindowBooking(
                cancelledInterior.Id,
                BookingVO.BookingStatus.Cancelled,
                new DateOnly(2026, 12, 14),
                new TimeSpan(18, 0, 0),
                new TimeSpan(20, 0, 0))
        };

        ConfigureInitialPageData(
            new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" },
            new FloorVO
            {
                Id = Guid.NewGuid(),
                Name = "Main",
                TableList = new List<TableVO>
                {
                    matchingAtStart,
                    matchingInterior,
                    matchingAtEnd,
                    cancelledInterior
                }
            },
            bookings,
            new List<ArrivalVO>());

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("Main", cut.Markup));

        var instanceType = cut.Instance.GetType();
        instanceType.GetField("BookingList", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(cut.Instance, bookings);
        instanceType.GetProperty("FloorList", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(
                cut.Instance,
                new List<FloorVO>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        Name = "Main",
                        TableList = new List<TableVO>
                        {
                            matchingAtStart,
                            matchingInterior,
                            matchingAtEnd,
                            cancelledInterior
                        }
                    }
                });

        matchingAtStart.Status = TableVO.TableStatus.Available;
        matchingInterior.Status = TableVO.TableStatus.Available;
        matchingAtEnd.Status = TableVO.TableStatus.Available;
        cancelledInterior.Status = TableVO.TableStatus.Available;

        instanceType.GetMethod(
                "ApplyActiveBookingReservations",
                BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(cut.Instance, new object[] { now });

        Assert.Equal(TableVO.TableStatus.Reserved, matchingAtStart.Status);
        Assert.Equal(TableVO.TableStatus.Reserved, matchingInterior.Status);
        Assert.Equal(TableVO.TableStatus.Available, matchingAtEnd.Status);
        Assert.Equal(TableVO.TableStatus.Available, cancelledInterior.Status);
    }

    [Fact]
    public void Dashboard_OnlySeatedArrivalsMarkCheckedInTablesAsSeated()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var seatedTable = new TableVO { Id = Guid.NewGuid(), Name = "Seated" };
        var arrivedTable = new TableVO { Id = Guid.NewGuid(), Name = "Arrived" };
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { seatedTable, arrivedTable }
        };
        var now = DateTime.Now;
        var bookings = new List<BookingVO>
        {
            CreateLocalWindowBooking(
                seatedTable.Id,
                BookingVO.BookingStatus.CheckedIn,
                DateOnly.FromDateTime(now),
                now.TimeOfDay.Subtract(TimeSpan.FromMinutes(30)),
                now.TimeOfDay.Add(TimeSpan.FromHours(1))),
            CreateLocalWindowBooking(
                arrivedTable.Id,
                BookingVO.BookingStatus.CheckedIn,
                DateOnly.FromDateTime(now),
                now.TimeOfDay.Subtract(TimeSpan.FromMinutes(30)),
                now.TimeOfDay.Add(TimeSpan.FromHours(1)))
        };
        var arrivals = new List<ArrivalVO>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Status = ArrivalVO.ArrivalStatus.Seated,
                ArrivalTable = new TableVO { Id = seatedTable.Id }
            },
            new()
            {
                Id = Guid.NewGuid(),
                Status = ArrivalVO.ArrivalStatus.Arrived,
                ArrivalTable = new TableVO { Id = arrivedTable.Id }
            }
        };
        ConfigureInitialPageData(venue, floor, bookings, arrivals);
        _fdm.Setup(fdm => fdm.LinkSeatedArrivalsToTables(
                It.IsAny<IList<TableVO>>(),
                It.IsAny<IList<ArrivalVO>>()))
            .Callback<IList<TableVO>, IList<ArrivalVO>>((tables, fetchedArrivals) =>
                new ArrivalBE().LinkSeatedArrivalsToTables(tables, fetchedArrivals));

        var cut = RenderComponent<PageDashboard>();

        cut.WaitForAssertion(() =>
        {
            Assert.Same(arrivals[0], seatedTable.Arrival);
            Assert.Null(arrivedTable.Arrival);
            Assert.Equal(TableVO.TableStatus.Seated, seatedTable.Status);
            Assert.Equal(TableVO.TableStatus.Available, arrivedTable.Status);
            _fdm.Verify(fdm => fdm.LinkSeatedArrivalsToTables(
                It.Is<IList<TableVO>>(tables => tables.Contains(seatedTable) && tables.Contains(arrivedTable)),
                arrivals), Times.Once);
        });
    }

    [Fact]
    public void BookingStatusFilter_ToggleAndReset_UpdateSearchStatusesAndRefreshBookingList()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            TableList = new List<TableVO>()
        };
        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO>(),
            new List<ArrivalVO>());
        var capturedStatuses = new List<IList<BookingVO.BookingStatus>>();
        _fdm.Setup(fdm => fdm.GetBookingList(It.IsAny<BookingSH>()))
            .Callback<BookingSH>(search =>
                capturedStatuses.Add(search.BookingStatusList.ToList()))
            .ReturnsAsync(new List<BookingVO>());

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("Status", cut.Markup));

        var bookingSearchesBeforeToggle = _fdm.Invocations.Count(
            invocation => invocation.Method.Name == nameof(IDashboardFDM.GetBookingList));
        cut.InvokeAsync(() =>
            cut.FindAll(".booking-status-toggle")
                .Single(button => button.TextContent.Trim() == "Checked in")
                .Click());

        cut.WaitForAssertion(() =>
        {
            Assert.True(
                _fdm.Invocations.Count(
                    invocation => invocation.Method.Name == nameof(IDashboardFDM.GetBookingList)) > bookingSearchesBeforeToggle);
            Assert.Contains(
                capturedStatuses.Last(),
                status => status == BookingVO.BookingStatus.CheckedIn);
        });

        var bookingSearchesBeforeReset = _fdm.Invocations.Count(
            invocation => invocation.Method.Name == nameof(IDashboardFDM.GetBookingList));
        cut.InvokeAsync(() =>
            cut.FindAll("button")
                .Single(button => button.TextContent.Trim() == "Reset")
                .Click());

        cut.WaitForAssertion(() =>
        {
            Assert.True(
                _fdm.Invocations.Count(
                    invocation => invocation.Method.Name == nameof(IDashboardFDM.GetBookingList)) > bookingSearchesBeforeReset);
            Assert.Equal(
                new[]
                {
                    BookingVO.BookingStatus.Active,
                    BookingVO.BookingStatus.Cancelled
                },
                capturedStatuses.Last());
        });
    }

    [Fact]
    public async Task BookingDetailButton_OpensGuestAndReferenceDetails()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO { Id = Guid.NewGuid(), Name = "Window 4", Capacity = 4 };
        var booking = CreateBooking(
            "BB-DETAIL",
            "Detail Guest",
            BookingVO.BookingStatus.Active,
            table,
            DateTime.UtcNow.AddHours(1));
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO> { booking },
            new List<ArrivalVO>());

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("BB-DETAIL", cut.Markup));

        await cut.InvokeAsync(() => cut.Find(".booking-detail-button").Click());

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("booking-detail-dialog", cut.Markup);
            Assert.Contains("Detail Guest", cut.Markup);
            Assert.Contains("Window 4", cut.Markup);
        });
    }

    [Fact]
    public void FloorTableStatus_IsDisplayedWithoutManualStatusControls()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1",
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO>(),
            new List<ArrivalVO>());

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("T1", cut.Markup));

        Assert.Equal(TableVO.TableStatus.Available, table.Status);
        Assert.Empty(cut.FindAll(".table-status-panel"));
        Assert.Empty(cut.FindAll("button.mobile-floor-table"));
        Assert.Null(cut.Find("g.table-node").GetAttribute("role"));
    }

    [Fact]
    public void MobileMarkup_ExposesBookingDataLabelsAndFloorTableCards()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Mobile Table",
            Capacity = 4,
            Status = TableVO.TableStatus.Available
        };
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };
        var booking = CreateBooking(
            "BB-MOBILE",
            "Mobile Guest",
            BookingVO.BookingStatus.Active,
            table,
            DateTime.UtcNow.AddHours(1));

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO> { booking },
            new List<ArrivalVO>());

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("BB-MOBILE", cut.Markup));

        var labeledCells = cut.FindAll(".booking-table tbody td[data-label]");
        Assert.Equal(7, labeledCells.Count);
        Assert.Equal(
            new[]
            {
                "Select",
                "Booking",
                "Guest",
                "Date and time",
                "Party",
                "Table",
                "Status"
            },
            labeledCells.Select(cell => cell.GetAttribute("data-label")));

        Assert.Contains(
            cut.FindAll(".mobile-floor-table"),
            mobileTable => mobileTable.TextContent.Contains("Mobile Table"));
        Assert.Equal("DIV", cut.Find(".mobile-floor-table").TagName);
        Assert.Null(cut.Find("g.table-node").GetAttribute("tabindex"));
    }

    [Fact]
    public void BulkBookingSelection_CancelsSelectedBookingsAndReportsResult()
    {
        var venue = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" };
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Capacity = 4 };
        var active = CreateBooking(
            "BB-BULK",
            "Bulk Guest",
            BookingVO.BookingStatus.Active,
            table,
            DateTime.UtcNow.AddHours(1));
        var floor = new FloorVO
        {
            Id = Guid.NewGuid(),
            Name = "Main",
            Restaurant = venue,
            TableList = new List<TableVO> { table }
        };

        ConfigureInitialPageData(
            venue,
            floor,
            new List<BookingVO> { active },
            new List<ArrivalVO>());

        IList<BookingVO>? changedBookings = null;
        BookingVO.BookingStatus changedStatus = default;
        _fdm.Setup(fdm => fdm.ChangeBookingStatuses(
                It.IsAny<IList<BookingVO>>(),
                It.IsAny<BookingVO.BookingStatus>()))
            .Callback<IList<BookingVO>, BookingVO.BookingStatus>((bookings, status) =>
            {
                changedBookings = bookings;
                changedStatus = status;
            })
            .ReturnsAsync(new Data.DTO.BulkStatusChangeResult(
                1,
                0,
                Array.Empty<string>()));

        var cut = RenderComponent<PageDashboard>();
        cut.WaitForAssertion(() => Assert.Contains("BB-BULK", cut.Markup));

        cut.Find(".booking-select-cell input").Change(true);
        cut.FindAll("button")
            .Single(button => button.TextContent.Trim() == "Cancel selected")
            .Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(changedBookings);
            Assert.Contains(active, changedBookings!);
            Assert.Equal(BookingVO.BookingStatus.Cancelled, changedStatus);
        });
    }

    [Fact]
    public void BuildBookingCsv_EscapesFieldsAndIncludesOwnerOperationsColumns()
    {
        var booking = CreateBooking(
            "BB,\"1\"",
            "Guest, Jr.",
            BookingVO.BookingStatus.Active,
            new TableVO { Id = Guid.NewGuid(), Name = "Window, 4" },
            new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc));
        booking.Note = "Quiet\r\narea";

        var csv = PageDashboard.BuildBookingCsv(new List<BookingVO> { booking });

        Assert.StartsWith(
            "Reference,Guest,Phone,Email,Date,From,To,Party,Table,Occasion,Status,Notes",
            csv);
        Assert.Contains("\"BB,\"\"1\"\"\"", csv);
        Assert.Contains("\"Guest, Jr.\"", csv);
        Assert.Contains("\"Window, 4\"", csv);
        Assert.Contains("\"Quiet\r\narea\"", csv);
    }

    private void ConfigureInitialPageData(
        RestaurantVO venue,
        FloorVO floor,
        IList<BookingVO> bookings,
        IList<ArrivalVO> arrivals)
    {
        _fdm.Setup(fdm => fdm.GetResturantList())
            .ReturnsAsync(new List<RestaurantVO> { venue });
        _fdm.Setup(fdm => fdm.GetFloorListBy(It.IsAny<RestaurantVO>()))
            .ReturnsAsync(new List<FloorVO> { floor });
        _fdm.Setup(fdm => fdm.GetBookingList(It.IsAny<BookingSH>()))
            .ReturnsAsync(bookings);
        _fdm.Setup(fdm => fdm.GetArrivalList(It.IsAny<RestaurantVO>()))
            .ReturnsAsync(arrivals);
        _fdm.Setup(fdm => fdm.GetBookingSummary(It.IsAny<IList<BookingVO>>(), It.IsAny<BookingSH>()))
            .ReturnsAsync(new BookingDashboardSummaryDTO
            {
                TotalBookings = bookings.Count,
                ActiveCount = bookings.Count(booking => booking.Status == BookingVO.BookingStatus.Active),
                CancelledCount = bookings.Count(booking => booking.Status == BookingVO.BookingStatus.Cancelled),
                NextTwoHours = bookings.Where(booking =>
                        booking.Status == BookingVO.BookingStatus.Active
                        && booking.FromDateTimeUTC <= DateTime.UtcNow.AddHours(2))
                    .ToList()
            });
        _fdm.Setup(fdm => fdm.GetOperationsVenuesAsync())
            .ReturnsAsync(new List<RestaurantVO> { venue });
        _fdm.Setup(fdm => fdm.ProcessSite()).Returns(Task.CompletedTask);
    }

    private static BookingVO CreateBooking(
        string reference,
        string guestName,
        BookingVO.BookingStatus status,
        TableVO table,
        DateTime fromUtc)
    {
        var booking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Reference = reference,
            Status = status,
            GuestCount = 3,
            Occasion = "Dinner",
            BookingTable = table,
            Customer = new CustomerVO
            {
                Name = guestName,
                Phone = "555-0101",
                Email = "guest@example.test"
            },
            TimeZoneInfo = TimeZoneInfo.Utc,
            FromDateTimeUTC = fromUtc.ToUniversalTime(),
            ToDateTimeUTC = fromUtc.ToUniversalTime().AddHours(2)
        };
        return booking;
    }

    private static BookingVO CreateLocalWindowBooking(
        Guid tableId,
        BookingVO.BookingStatus status,
        DateOnly date,
        TimeSpan fromTime,
        TimeSpan toTime)
        => new()
        {
            Id = Guid.NewGuid(),
            Status = status,
            Date = date,
            FromTime = fromTime,
            ToTime = toTime,
            BookingTable = new TableVO { Id = tableId }
        };
}
