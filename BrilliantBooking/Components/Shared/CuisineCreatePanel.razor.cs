using Microsoft.AspNetCore.Components;

namespace BrilliantBooking.Components.Shared;

public class CuisineCreateArgs
{
    public string NewCuisineName { get; set; } = string.Empty;
    public string CuisineFeedback { get; set; } = string.Empty;
    public bool CuisineFeedbackIsError { get; set; } = false;
}

public partial class CuisineCreatePanel
{
    [Parameter, EditorRequired]
    public string InputClass { get; set; } = string.Empty;

    [Parameter]
    public bool IsCreatingCuisine { get; set; }

    [Parameter]
    public EventCallback OnCancel { get; set; }

    [Parameter]
    public EventCallback<CuisineCreateArgs> OnCreate { get; set; }

    private bool IsAddingCuisine { get; set; }
    public string NewCuisineName { get; set; } = string.Empty;
    private string CuisineFeedback { get; set; } = string.Empty;
    private bool CuisineFeedbackIsError { get; set; }

    public void Show()
    {
        IsAddingCuisine = true;
        StateHasChanged();
    }

    private void HandleOnCancel()
    {
        IsAddingCuisine = false;
    }
    private async Task HandleOnCreate()
    {
        CuisineCreateArgs args = new()
        {
            NewCuisineName = NewCuisineName

        };
        await OnCreate.InvokeAsync(args);

        CuisineFeedbackIsError = args.CuisineFeedbackIsError;
        CuisineFeedback = args.CuisineFeedback;

        if(!args.CuisineFeedbackIsError)
        {
            NewCuisineName = string.Empty;

            IsAddingCuisine = false;
        }
    }
}
