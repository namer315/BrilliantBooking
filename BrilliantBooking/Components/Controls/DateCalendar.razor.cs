using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace BrilliantBooking.Components.Controls;

public partial class DateCalendar
{
    private DateOnly _displayedMonth;
    private DateOnly _lastSelectedDate;

    private DateOnly Today
    {
        get
        {
            TimeZoneInfo zone = TimeZoneInfo ?? System.TimeZoneInfo.Local;
            DateTime localNow = System.TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
            return DateOnly.FromDateTime(localNow);
        }
    }

    [Parameter] public DateOnly SelectedDate { get; set; }

    [Parameter] public EventCallback<DateOnly> SelectedDateChanged { get; set; }

    [Parameter] public DateTime? SelectedDateTime { get; set; }

    [Parameter] public EventCallback<DateTime> SelectedDateTimeChanged { get; set; }

    [Parameter] public TimeZoneInfo? TimeZoneInfo { get; set; }

    private DateOnly CurrentDate => SelectedDateTime.HasValue
        ? DateOnly.FromDateTime(SelectedDateTime.Value)
        : SelectedDate;

    protected override void OnParametersSet()
    {
        var current = CurrentDate;

        if (_displayedMonth == default || current != _lastSelectedDate)
        {
            _lastSelectedDate = current;
            _displayedMonth = new DateOnly(current.Year, current.Month, 1);
        }
    }

    private async Task SelectDate(DateOnly date)
    {
        await SelectedDateChanged.InvokeAsync(date);

        if (SelectedDateTimeChanged.HasDelegate)
        {
            var time = SelectedDateTime.HasValue
                ? TimeOnly.FromDateTime(SelectedDateTime.Value)
                : TimeOnly.MinValue;

            await SelectedDateTimeChanged.InvokeAsync(date.ToDateTime(time));
        }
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
