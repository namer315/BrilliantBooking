using BrilliantBooking.Extensions;
using Data.Common;
using Data.DTO;
using Data.VO;
using BrilliantBooking.Services;
using FDM;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;
using System.Text.Json;
using Data.VO.Booking;
using Data.VO.Restaurant;
using static Data.VO.MenuVO;
using Data.Exceptions;
using static BrilliantBooking.Components.Controls.MessageBox;

namespace BrilliantBooking.Components.Pages;

[NavigationRoute(NavigationRoutes.LogIn)]
[RouteAccess]
public partial class PageLogin
{
    [Inject] private IDataProtectionProvider DataProtectionProvider { get; set; } = default!;

    private UserFDM _fdm = new UserFDM();
    private SignInDTO _signIn = new();
    private SignUpDTO _signUp = new();
    public UserVO.UserType UserType { get; set; } = UserVO.UserType.Client;
    private bool _isSignIn = true;
    private bool _isBusy;
    private string? _errorMessage;
    private bool _showPassword;
    private bool _showConfirmPassword;
    private string? _returnUrl;
    private BookingVO? _draftBooking;
    private readonly BookingFDM _bookingFdm = new();

    [SupplyParameterFromQuery(Name = "returnUrl")]
    public string? ReturnUrl
    {
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            string decoded = Uri.UnescapeDataString(value);
            if (Uri.TryCreate(decoded, UriKind.Absolute, out Uri? absoluteUri))
            {
                Uri baseUri = new Uri(NavigationManager.BaseUri);
                if (!string.Equals(
                        absoluteUri.Scheme,
                        baseUri.Scheme,
                        StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(
                        absoluteUri.Authority,
                        baseUri.Authority,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                decoded = absoluteUri.PathAndQuery;
            }

            if (!decoded.StartsWith("/", StringComparison.Ordinal)
                || decoded.StartsWith("//", StringComparison.Ordinal))
                return;

            _returnUrl = decoded;
        }
    }

    private string PasswordInputType => _showPassword ? "text" : "password";

    private string ConfirmPasswordInputType => _showConfirmPassword ? "text" : "password";

    protected override async Task OnInitializedAsync()
    {
        if (string.IsNullOrWhiteSpace(_returnUrl))
            return;

        string queryText = _returnUrl.Contains('?')
            ? _returnUrl.Substring(_returnUrl.IndexOf('?') + 1)
            : string.Empty;
        if (string.IsNullOrWhiteSpace(queryText))
            return;

        var query = QueryHelpers.ParseQuery(queryText);
        if (!query.TryGetValue("qR", out var restaurantValue)
            || !Guid.TryParse(restaurantValue.ToString(), out Guid restaurantId))
            return;

        _draftBooking = await _bookingFdm.GetNew(restaurantId);
        _draftBooking.TimeZoneInfo = TimeZoneInfo;

        if (query.TryGetValue("qD", out var dateValue)
            && DateOnly.TryParseExact(dateValue.ToString(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateOnly date)
            && query.TryGetValue("qT", out var timeValue)
            && TimeOnly.TryParseExact(timeValue.ToString(), "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out TimeOnly time))
        {
            _draftBooking.SetFromDateTimeLocalWithOneHourDuration(date.ToDateTime(time));
        }

        if (query.TryGetValue("qP", out var partyValue)
            && int.TryParse(partyValue.ToString(), out int partySize)
            && partySize is >= 1 and <= 8)
        {
            _draftBooking.GuestCount = partySize;
        }
    }

    private bool PasswordsMismatch =>
        !string.IsNullOrEmpty(_signUp.ConfirmPassword) && _signUp.Password != _signUp.ConfirmPassword;

    private int PasswordStrength
    {
        get
        {
            var password = _signUp.Password ?? string.Empty;
            if (password.Length == 0)
            {
                return 0;
            }

            var score = 0;
            if (password.Length >= 8) score++;
            if (password.Any(char.IsUpper) && password.Any(char.IsLower)) score++;
            if (password.Any(char.IsDigit)) score++;
            if (password.Any(c => !char.IsLetterOrDigit(c))) score++;
            return score;
        }
    }

    private void TogglePasswordVisibility()
    {
        _showPassword = !_showPassword;
    }

    private void ToggleConfirmPasswordVisibility()
    {
        _showConfirmPassword = !_showConfirmPassword;
    }

    private void ShowSocialPlaceholder(string provider)
    {
        ShowMessage($"{provider} sign-in is not available yet.", "Coming soon");
    }

    private void ShowForgotPassword()
    {
        ShowMessage("Password reset instructions will be sent to your email.", "Forgot password");
    }

    private void ShowSignIn()
    {
        _isSignIn = true;
        _errorMessage = null;
    }

    private void ShowSignUp()
    {
        _isSignIn = false;
        _errorMessage = null;
    }

    private void SelectClient()
    {
        UserType = UserVO.UserType.Client;
    }

    private void SelectOwner()
    {
        UserType = UserVO.UserType.Owner;
    }

    private async Task HandleSignInAsync()
    {
        _errorMessage = null;
        await RunAsync(async () =>
        {
            _signIn.Type = UserType;
            if (await _fdm.SignInAsync(_signIn) is UserVO user)
            {
                await SessionService.SetOnlineUserSessionAsync(user);

                if (_signIn.RememberMe)
                {
                    var protector = DataProtectionProvider.CreateProtector(NameKeys.LoginCredentialsProtectionPurpose);
                    var signInJson = JsonSerializer.Serialize(_signIn);
                    var protectedCredentials = protector.Protect(signInJson);
                    var cookieValue = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(protectedCredentials));

                    await JS.SetCookieAsync(NameKeys.LoginCredentialsCookieName , cookieValue , 30);
                }

                if (!string.IsNullOrWhiteSpace(_returnUrl))
                {
                    NavigationManager.NavigateTo(_returnUrl, true);
                }
                else
                {
                    NavigationManager.DefaultPage();
                }

                ShowMessage("Signed in successfully." , "Welcome");
            }
        });
    }

    private async Task HandleSignUpAsync()
    {
        _errorMessage = null;
        if (PasswordsMismatch)
        {
            _errorMessage = "Passwords do not match.";
            ShowWarning(_errorMessage);
            return;
        }

        await RunAsync(async () =>
        {
            _signUp.Type = UserType;
            if (await _fdm.SignUpAsync(_signUp) is UserVO user)
            {

                _signIn.Email = user.Email;
                _signIn.Password = _signUp.Password;

                ShowMessage($"Your account has been created successfully, {user.Name}. Welcome to Brilliant Booking!", "Welcome");
                _isSignIn = true;

                ShowSignIn();
                await HandleSignInAsync();
            }
        });
    }

    private async Task RunAsync(Func<Task> action)
    {
        _isBusy = true;
        try
        {
            await action().ShowProcessing(this);
        }
        catch (Exception ex)
        {
            if (ex.HResult == (int)ErrorCode.UserNotRegistered)
            {
                if ((await ShowExceptionAsync(ex , buttonMode: MessageBoxButtonMode.YesNo)) is MessageBoxResult result && result == MessageBoxResult.Yes)
                {
                    ShowSignUp();
                    _signUp.Email = _signIn.Email;
                }
            }
            else
                ShowException(ex);
        }
        finally
        {
            _isBusy = false;
        }
    }

}