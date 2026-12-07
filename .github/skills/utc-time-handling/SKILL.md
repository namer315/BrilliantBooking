---
name: utc-time-handling
Use when working with FromTime, ToTime, time inputs,
---

# UTC Time Handling

## Overview

Booking times are stored and processed in UTC. The browser's time zone is applied only in the Blazor UI, right before display and right after user input. Business and data code never performs time zone conversion and never calls JavaScript.

## Layer Rules

| Layer | Time rule |
|---|---|
| `Data` | Store UTC `TimeSpan` values. No conversion. |
| `Business` | Compare, validate, and persist UTC values. No JS calls, no time zone lookups. |
| `FDM` | Delegate only. No conversion. |
| `BrilliantBooking` (UI) | Convert UTC to local for display. Convert local to UTC on input. |

## Conversion Extensions

Defined in `BrilliantBooking\Extensions\IJSRuntimeExtensions.cs`:

```csharp
public static async Task<DateTime> UtcToUserTimeAsync(this DateTime utcDateTime, IJSRuntime js)
public static async Task<DateTime> UserTimeToUtcAsync(this DateTime localDateTime, IJSRuntime js)
```

- Both take a `DateTime` and return a `DateTime`. Use `.TimeOfDay` for `TimeSpan` values.
- `GetUserTimeZoneAsync` is private. Do not call it from components.
- `DateTime.SpecifyKind` is handled inside the extensions. Pass raw values.

## Converting TimeSpan Fields in a Page

The conversion methods take a `DateTime`, so a `TimeSpan` is wrapped in a `DateTime` on the booking's day with `TimeOnly.FromTimeSpan`, converted, and read back with `.TimeOfDay`. The example below uses `Booking.Date` for that day.

```csharp
private async Task<TimeSpan> ToLocalTimeOfDayAsync(TimeSpan utcTime)
{
	var utc = Booking.Date.ToDateTime(TimeOnly.FromTimeSpan(utcTime));
	var local = await utc.UtcToUserTimeAsync(JS);
	return local.TimeOfDay;
}

private async Task<TimeSpan> ToUtcTimeOfDayAsync(TimeSpan localTime)
{
	var local = Booking.Date.ToDateTime(TimeOnly.FromTimeSpan(localTime));
	var utc = await local.UserTimeToUtcAsync(JS);
	return utc.TimeOfDay;
}
```

- Use `JS` from `PageBase` (`[Inject] public IJSRuntime JS`). Do not inject a second `IJSRuntime`.

## UI Wiring Pattern

1. Keep local values in fields, for example `FromTimeLocal` and `ToTimeLocal`.
2. Refresh them after loading data and after any change to `FromTime` or `ToTime`.
3. On `@onchange`, parse the local value, convert to UTC, store it in the model, then refresh the local fields.
4. Do not bind the input directly to the UTC `TimeSpan`.

## Formatting Rules

| Type | Format | Example |
|---|---|---|
| `TimeSpan` | `hh\:mm` | `FromTimeLocal.ToString(@"hh\:mm")` |
| `DateTime` / `TimeOnly` | `HH:mm` | `dt.ToString("HH:mm")` |

Do not use `HH` in a `TimeSpan` custom format. It throws `FormatException` at render time.

## Do Not

- Do not call `UtcToUserTimeAsync` or `UserTimeToUtcAsync` from `Business`, `Data`, or `FDM`.
- Do not bind a `<input type="time">` directly to a UTC `TimeSpan`.
- Do not hard-code time offsets such as `DateTime.UtcNow.AddHours(3)` for user-facing time. Use the conversion extensions in the UI.
- Do not convert on the server with `TimeZoneInfo.Local`.
- Do not change the stored value type from UTC to local.

## Known Pattern to Review

These existing usages hard-code a UTC+3 offset. Treat them as legacy and do not copy them:

- `Business\BookingBE.cs` in `GetNew`: `DateTime.UtcNow.AddHours(3)` and `AddHours(4)`.

## Checklist

- [ ] Stored and compared values are UTC.
- [ ] Business and Data code has no JS or time zone calls.
- [ ] Each `TimeSpan` conversion goes through `TimeOnly.FromTimeSpan`.
- [ ] Conversions run in the page code-behind with `JS`.
- [ ] Inputs use local fields, and changes convert back to UTC before saving.
- [ ] `TimeSpan` formats use `hh\:mm`.
- [ ] No hard-coded offsets were added.

## Example: Time Input Handler

```csharp
private async Task OnFromTimeChangedAsync(ChangeEventArgs e)
{
	if (!TimeSpan.TryParse(e.Value?.ToString(), out var from))
	{
		return;
	}

	Booking.FromTime = await ToUtcTimeOfDayAsync(from);
	if (Booking.ToTime <= Booking.FromTime)
	{
		Booking.ToTime = Booking.FromTime.Add(TimeSpan.FromHours(1));
	}
	await RefreshLocalTimesAsync();
}
```
