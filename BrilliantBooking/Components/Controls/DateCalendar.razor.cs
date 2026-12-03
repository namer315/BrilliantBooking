using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace BrilliantBooking.Components.Controls;

public partial class DateCalendar
{
    private DateOnly _displayedMonth;
    private DateOnly _lastSelectedDate;

    private DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    [Parameter] public DateOnly SelectedDate { get; set; }

    [Parameter] public EventCallback<DateOnly> SelectedDateChanged { get; set; }

    protected override void OnParametersSet()
    {
        if (_displayedMonth == default || SelectedDate != _lastSelectedDate)
        {
            _lastSelectedDate = SelectedDate;
            _displayedMonth = new DateOnly(SelectedDate.Year, SelectedDate.Month, 1);
        }
    }

    private async Task SelectDate(DateOnly date)
    {
        await SelectedDateChanged.InvokeAsync(date);
    }

    private void ChangeMonth(int months)
    {
        _displayedMonth = _displayedMonth.AddMonths(months);
    }

    private IEnumerable<DateOnly?> GetDays()
    {
        var leadingBlanks = ((int)_displayedMonth.DayOfWeek + 6) % 7;
        for (var i = 0; i < leadingBlanks; i++)
        {
            yield return null;
        }

        var daysInMonth = DateTime.DaysInMonth(_displayedMonth.Year, _displayedMonth.Month);
        for (var day = 1; day <= daysInMonth; day++)
        {
            yield return new DateOnly(_displayedMonth.Year, _displayedMonth.Month, day);
        }
    }
}
