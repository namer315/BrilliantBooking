using Bunit;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Data.VO.Restaurant;
using Microsoft.AspNetCore.Components;
using static Data.VO.Operations.ArrivalVO;
using ArrivalDetailDialogComponent = BrilliantBooking.Components.Dialog.ArrivalDetailDialog;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class ArrivalDetailDialogTests : TestContext
{
    [Fact]
    public void Render_ArrivedArrival_ShowsGuestDetailsAndSeatedAndCancelledActions()
    {
        var arrival = CreateArrival(ArrivalStatus.Arrived);

        var cut = RenderComponent<ArrivalDetailDialogComponent>(parameters => parameters
            .Add(component => component.Arrival, arrival)
            .Add(component => component.IsOpen, true));

        Assert.Contains("Guest One", cut.Markup);
        Assert.Contains("T4", cut.Markup);
        Assert.Contains("BB-100", cut.Markup);
        Assert.Contains("4 guests", cut.Markup);
        Assert.Contains("Birthday", cut.Markup);
        Assert.Contains("Seated", cut.Markup);
        Assert.Contains("Cancelled", cut.Markup);
    }

    [Fact]
    public void Render_SeatedArrival_ShowsOnlyCompletedAction()
    {
        var arrival = CreateArrival(ArrivalStatus.Seated);

        var cut = RenderComponent<ArrivalDetailDialogComponent>(parameters => parameters
            .Add(component => component.Arrival, arrival)
            .Add(component => component.IsOpen, true));

        Assert.Single(cut.FindAll(".arrival-dialog-actions button"));
        Assert.Equal("Completed", cut.Find(".arrival-dialog-actions button").TextContent.Trim());
    }

    [Theory]
    [InlineData(ArrivalStatus.Completed)]
    [InlineData(ArrivalStatus.Cancelled)]
    [InlineData(ArrivalStatus.NoShow)]
    [InlineData(ArrivalStatus.Expected)]
    public void Render_TerminalOrNoActionArrival_HidesStatusActions(ArrivalStatus status)
    {
        var arrival = CreateArrival(status);

        var cut = RenderComponent<ArrivalDetailDialogComponent>(parameters => parameters
            .Add(component => component.Arrival, arrival)
            .Add(component => component.IsOpen, true));

        Assert.Empty(cut.FindAll(".arrival-dialog-actions button"));
    }

    [Theory]
    [InlineData(ArrivalStatus.Arrived, ArrivalStatus.Seated)]
    [InlineData(ArrivalStatus.Arrived, ArrivalStatus.Cancelled)]
    [InlineData(ArrivalStatus.Seated, ArrivalStatus.Completed)]
    public void ApplyStatus_ClickedAction_ForwardsExactArrivalAndStatus(
        ArrivalStatus arrivalStatus,
        ArrivalStatus targetStatus)
    {
        var arrival = CreateArrival(arrivalStatus);
        (ArrivalVO Arrival, ArrivalStatus Status)? callbackValue = null;
        var callback = EventCallback.Factory.Create<(ArrivalVO Arrival, ArrivalStatus Status)>(
            this,
            value => callbackValue = value);

        var cut = RenderComponent<ArrivalDetailDialogComponent>(parameters => parameters
            .Add(component => component.Arrival, arrival)
            .Add(component => component.IsOpen, true)
            .Add(component => component.OnStatusChanged, callback));

        var actionButton = cut.FindAll(".arrival-dialog-actions button")
            .Single(button => button.TextContent.Trim() == targetStatus.ToString());

        actionButton.Click();

        Assert.NotNull(callbackValue);
        Assert.Same(arrival, callbackValue!.Value.Arrival);
        Assert.Equal(targetStatus, callbackValue.Value.Status);
    }

    private static ArrivalVO CreateArrival(ArrivalStatus status)
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T4",
            Capacity = 4,
            Zone = "Window"
        };
        var booking = new BookingVO
        {
            Id = Guid.NewGuid(),
            Reference = "BB-100",
            Occasion = "Birthday",
            Note = "Window preferred",
            Customer = new CustomerVO
            {
                Name = "Guest One",
                Phone = "555-0100",
                Email = "guest@example.test"
            }
        };
        var arrival = new ArrivalVO
        {
            Id = Guid.NewGuid(),
            Status = status,
            PartySize = 4,
            Tags = "VIP",
            Time = new TimeSpan(18, 30, 0),
            Restaurant = new RestaurantVO { Id = Guid.NewGuid(), Name = "Venue A" },
            Booking = booking,
            ArrivalTable = table
        };
        booking.Arrival = arrival;
        return arrival;
    }
}
