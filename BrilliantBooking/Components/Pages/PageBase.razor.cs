using BrilliantBooking.Components.Controls;
using BrilliantBooking.Extensions;
using BrilliantBooking.Services;
using Data.Managers;
using Data.Services;
using Data.VO.Customer;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using static Data.VO.MenuVO;

namespace BrilliantBooking.Components.Pages;

public partial class PageBase : IDisposable
{
    private bool _disposed;

    [Inject] public NavigationManager NavigationManager { get; set; }
    [Inject] private ILogger<PageBase> Logger { get; set; } = default!;
    private IJSRuntime _js;
    [Inject] public IJSRuntime JS
    {
        get
        {
            return _js;
        }
        set
        {
            _js = value;
        }
    }

    private SessionService _sessionService;
    [Inject]
    protected SessionService SessionService
    {
        get
        {
            return _sessionService;
        }
        set
        {
            _sessionService = value;
            //value.SendOnlineUserKeyToBackEnd();
        }
    }

    [Inject] private NHibernateSessionScope NHibernateSessionScope { get; set; } = default!;
    [Inject] private IMessageBoxService MessageBoxService { get; set; } = default!;
    [Inject] public LoadingService LoadingService { get; set; } = default!;



    #region Parameter
    public string PageMode { get; set; } = null;
    // The raw string from the URL route (e.g., "New", "new", "d3b07384-...")
    [Parameter] public string? Id { get; set; }
    public bool IsNew => Id is not null && string.Equals(Id , RouteUrlService.New , StringComparison.OrdinalIgnoreCase);

    public System.TimeZoneInfo TimeZoneInfo { get; set; } = System.TimeZoneInfo.Local;
    private bool _timeZoneInitialized;

    #endregion

    #region user
    public bool HasUser => UserSessionManager.IskeyExist && UserSessionManager.CurrentUser is not null;
    public bool IsCustomer => HasUser && UserSessionManager.CurrentUser.Customer is not null;
    public CustomerVO Customer => IsCustomer ? UserSessionManager.CurrentUser.Customer : null;
    public bool IsOwner => HasUser && UserSessionManager.CurrentUser.Owner is not null;
    #endregion

    #region life
    public virtual void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
    }
    #endregion

    #region Initialize

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (!firstRender || _timeZoneInitialized || !RendererInfo.IsInteractive)
        {
            return;
        }

        _timeZoneInitialized = true;
        try
        {
            TimeZoneInfo = await JS.GetUserTimeZoneInfoAsync();
        }
        catch (JSException ex)
        {
            Logger.LogWarning(ex, "Unable to resolve the browser time zone.");
        }
        catch (TimeZoneNotFoundException ex)
        {
            Logger.LogWarning(ex, "The browser time zone is not available on this server.");
        }
        catch (InvalidTimeZoneException ex)
        {
            Logger.LogWarning(ex, "The browser time zone could not be applied.");
        }

        try
        {
            await JS.InvokeVoidAsync("sessionHeartbeat.start");
        }
        catch (JSException ex)
        {
            Logger.LogWarning(ex, "Unable to start the session heartbeat.");
        }

        StateHasChanged();
    }
    #endregion

    /// <summary>
    /// Parses the route ID. Returns null if "New", a Guid if valid, or throws if invalid.
    /// </summary>
    protected Guid? GetEntityId()
    {
        // 1. Handle "New" (Case-insensitive)
        if (string.Equals(Id , RouteUrlService.New , StringComparison.OrdinalIgnoreCase))
        {
            return null; // Null implies "Create Mode"
        }

        // 2. Handle Guid (Edit Mode)
        if (Guid.TryParse(Id , out var parsedGuid) && parsedGuid != Guid.Empty)
        {
            return parsedGuid;
        }

        // 3. Invalid Route -> Throw
        //NavigateToErroPage($"Invalid route parameter '{Id}'. Must be a GUID or 'new'.");
        throw new ArgumentException($"The route parameter '{Id}' is invalid. It must be a GUID or 'New'.");
    }

    #region IMessageBoxService
    public void ShowMessage(string text , string title = "Confirmation")
    {
        MessageBoxService?.ShowMessage(text , title);
    }
    public void ShowException(Exception ex , string title = "Error")
    {
        MessageBoxService.ShowException(ex , title);
    }
    public async Task<MessageBox.MessageBoxResult> ShowExceptionAsync(Exception ex , string title = "Error" , MessageBox.MessageBoxButtonMode buttonMode = MessageBox.MessageBoxButtonMode.OK)
    {
        return await MessageBoxService.ShowExceptionAsync(ex , title, buttonMode);
    }
    public void ShowWarning(string text , string title = "Warning")
    {
        MessageBoxService?.ShowWarning(text , title);
    }

    #endregion

    #region Navigation
    public void NavigateTo(NavigationRoutes route)
    {
        NavigationManager.NavigateTo(RouteUrlService.Url(route));
    }
    public void NavigateTo(NavigationRoutes route , Guid id)
    {
        NavigationManager.NavigateTo(RouteUrlService.Url(route , id));
    }
    public void NavigateToNew(NavigationRoutes route)
    {
        NavigationManager.NavigateTo(RouteUrlService.UrlNew(route));
    }

    #endregion
}