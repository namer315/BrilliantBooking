using Data.Search;
using Data.VO.Restaurant;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace BrilliantBooking.Components.Controls;

public partial class RestaurantAutocomplete : IDisposable
{
    private const int MinimumLength = 3;
    private const int MaximumSuggestions = 5;
    private const int DebounceMilliseconds = 250;

    private readonly RestaurantFDM _fdm = new();
    private List<RestaurantVO> _suggestions = new();
    private CancellationTokenSource? _cts;
    private bool _isOpen;
    private int _activeIndex = -1;

    [Parameter] public string Text { get; set; } = string.Empty;

    [Parameter] public EventCallback<string> TextChanged { get; set; }

    [Parameter] public EventCallback<RestaurantVO> OnSelected { get; set; }

    private async Task OnInput(ChangeEventArgs e)
    {
        Text = e.Value?.ToString() ?? string.Empty;
        await TextChanged.InvokeAsync(Text);
        await SearchAsync(Text);
    }

    private async Task SearchAsync(string text)
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        try
        {
            await Task.Delay(DebounceMilliseconds, token);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        var term = text.Trim();
        if (term.Length < MinimumLength)
        {
            Close();
            return;
        }

        IList<RestaurantVO> results;
        try
        {
            results = await _fdm.GetRestaurantLsitBy(new RestaurantSH { Text = term });
        }
        catch (Exception)
        {
            Close();
            return;
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        _suggestions = results.Take(MaximumSuggestions).ToList();
        _activeIndex = -1;
        _isOpen = _suggestions.Count > 0;
        StateHasChanged();
    }

    private async Task OnKeyDown(KeyboardEventArgs e)
    {
        if (!_isOpen)
        {
            return;
        }

        switch (e.Key)
        {
            case "ArrowDown":
                _activeIndex = (_activeIndex + 1) % _suggestions.Count;
                break;
            case "ArrowUp":
                _activeIndex = _activeIndex <= 0 ? _suggestions.Count - 1 : _activeIndex - 1;
                break;
            case "Enter" when _activeIndex >= 0:
                await SelectAsync(_suggestions[_activeIndex]);
                break;
            case "Escape":
                Close();
                break;
        }
    }

    private async Task SelectAsync(RestaurantVO restaurant)
    {
        Close();
        await OnSelected.InvokeAsync(restaurant);
    }

    private void OnFocusOut(FocusEventArgs e)
    {
        Close();
    }

    private void Close()
    {
        _isOpen = false;
        _activeIndex = -1;
        StateHasChanged();
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
