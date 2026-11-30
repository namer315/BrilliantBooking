using Data.VO.Operations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using static Data.VO.Operations.ArrivalVO;

namespace BrilliantBooking.Components.Dialog;

public partial class ArrivalDetailDialog : ComponentBase
{
    [Parameter]
    public ArrivalVO? Arrival { get; set; }

    [Parameter]
    public bool IsOpen { get; set; }

    [Parameter]
    public EventCallback<bool> IsOpenChanged { get; set; }

    [Parameter]
    public EventCallback<(ArrivalVO Arrival, ArrivalStatus Status)> OnStatusChanged { get; set; }

    private string GuestName => Arrival?.Booking?.Customer?.Name ?? Arrival?.GuestName ?? string.Empty;

    private string TableName => Arrival?.ArrivalTable?.Name ?? Arrival?.TableName ?? "Unassigned";

    private string TableCapacity => Arrival?.ArrivalTable is null ? "—" : $"{Arrival.ArrivalTable.Capacity} seats";

    private string Zone => Arrival?.ArrivalTable?.Zone ?? "—";

    private string Reference => Arrival?.Booking?.Reference ?? "—";

    private string Occasion => string.IsNullOrWhiteSpace(Arrival?.Booking?.Occasion) ? "—" : Arrival.Booking.Occasion;

    private string Phone => string.IsNullOrWhiteSpace(Arrival?.Booking?.Customer?.Phone) ? "—" : Arrival.Booking.Customer.Phone;

    private string Email => string.IsNullOrWhiteSpace(Arrival?.Booking?.Customer?.Email) ? "—" : Arrival.Booking.Customer.Email;

    private string Notes => string.IsNullOrWhiteSpace(Arrival?.Booking?.Note) ? "—" : Arrival.Booking.Note;

    private string RestaurantName => Arrival?.Restaurant?.Name ?? "—";

    private string TimeText => Arrival is null ? "--:--" : Arrival.Time.ToString(@"hh\:mm");

    private string StatusClass => Arrival?.Status switch
    {
        ArrivalStatus.Expected => "expected",
        ArrivalStatus.Arrived => "arrived",
        ArrivalStatus.Seated => "seated",
        ArrivalStatus.Completed => "completed",
        ArrivalStatus.NoShow => "no-show",
        ArrivalStatus.Cancelled => "cancelled",
        _ => "expected"
    };

    private IReadOnlyList<ArrivalStatus> GetAvailableActions() => Arrival?.Status switch
    {
        ArrivalStatus.Arrived => [ArrivalStatus.Seated, ArrivalStatus.Cancelled],
        ArrivalStatus.Seated => [ArrivalStatus.Completed],
        _ => []
    };

    private static string GetActionClass(ArrivalStatus status) => status switch
    {
        ArrivalStatus.Cancelled => "arrival-action danger",
        ArrivalStatus.Completed => "arrival-action success",
        _ => "arrival-action primary"
    };

    private async Task CloseAsync()
    {
        await IsOpenChanged.InvokeAsync(false);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
        {
            await CloseAsync();
        }
    }

    private async Task ApplyStatusAsync(ArrivalStatus status)
    {
        if (Arrival is null)
        {
            return;
        }

        await OnStatusChanged.InvokeAsync((Arrival, status));
    }
}
