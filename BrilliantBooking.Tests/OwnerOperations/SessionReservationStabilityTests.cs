using System.Text.Json;
using System.Text;
using BrilliantBooking.Services;
using Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.JSInterop;
using Moq;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class SessionReservationStabilityTests
{
    [Fact]
    public void SessionConfiguration_UsesEightHourTimeoutAndFiveMinuteHeartbeat()
    {
        string programSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "BrilliantBooking", "Program.cs"));
        string pageBaseSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBase.razor.cs"));
        string javascriptSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "wwwroot",
                "js",
                "site.js"));

        Assert.Contains("options.IdleTimeout = TimeSpan.FromHours(8)", programSource);
        Assert.Contains("options.Cookie.MaxAge = TimeSpan.FromHours(8)", programSource);
        Assert.Contains(
            "options.Cookie.Name = \"BrilliantBooking.Session\"",
            programSource);
        Assert.Contains("/session/status", programSource);
        Assert.Contains("/session/touch", programSource);
        Assert.Contains("sessionHeartbeat.start", pageBaseSource);
        Assert.Contains("fetch('/session/status'", javascriptSource);
        Assert.Contains("fetch('/session/touch'", javascriptSource);
        Assert.Contains("5 * 60 * 1000", javascriptSource);
        Assert.DoesNotContain(
            "window.dispatchEvent(new CustomEvent('brilliant-session-expired'))",
            javascriptSource);
    }

    [Fact]
    public void BlazorCircuitConfiguration_UsesRetainedCircuitsAndSignalRTiming()
    {
        string programSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "BrilliantBooking", "Program.cs"));

        Assert.Contains(
            "options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromHours(1)",
            programSource);
        Assert.Contains(
            "options.ClientTimeoutInterval = TimeSpan.FromSeconds(60)",
            programSource);
        Assert.Contains(
            "options.KeepAliveInterval = TimeSpan.FromSeconds(15)",
            programSource);
        Assert.Contains(
            "options.HandshakeTimeout = TimeSpan.FromSeconds(15)",
            programSource);
        Assert.Contains(
            "Database initialization failed; continuing with discovery error handling",
            programSource);
    }

    [Fact]
    public async Task SetObject_WithValidSession_LoadsWritesAndCommitsReservationSessionKey()
    {
        var session = new TestSession();

        var httpContext = new DefaultHttpContext();
        httpContext.Features.Set<ISessionFeature>(
            new TestSessionFeature { Session = session });
        var sut = new SessionService(
            new HttpContextAccessor { HttpContext = httpContext },
            Mock.Of<IJSRuntime>());
        var value = Guid.Parse("10000000-0000-0000-0000-000000000001");

        await sut.SetObject(NameKeys.UserSessionKey, value);

        Assert.Equal(
            JsonSerializer.Serialize(value),
            Encoding.UTF8.GetString(session.WrittenValues[NameKeys.UserSessionKey]));
        Assert.Equal(1, session.LoadCount);
        Assert.Equal(1, session.CommitCount);
    }

    [Fact]
    public void HasValidSessionKeys_ValidSerializedGuid_ReturnsTrue()
    {
        var key = Guid.Parse("20000000-0000-0000-0000-000000000002");
        var session = new TestSession();
        session.Set(
            NameKeys.UserSessionKey,
            Encoding.UTF8.GetBytes(JsonSerializer.Serialize(key)));

        var httpContext = new DefaultHttpContext();
        httpContext.Features.Set<ISessionFeature>(
            new TestSessionFeature { Session = session });
        var sut = new SessionService(
            new HttpContextAccessor { HttpContext = httpContext },
            Mock.Of<IJSRuntime>());

        Assert.True(sut.HasValidSessionKeys);
        Assert.Equal(key, sut.UserSessionKey);
    }

    [Fact]
    public void ReconnectRecoveryMarkup_ExposesRetryPausedResumeAndReloadStates()
    {
        string razorSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Layout",
                "ReconnectModal.razor"));
        string scriptSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Layout",
                "ReconnectModal.razor.js"));

        Assert.Contains("Rejoining the server", razorSource);
        Assert.Contains("Rejoin failed", razorSource);
        Assert.Contains("Retry", razorSource);
        Assert.Contains("The session has been paused", razorSource);
        Assert.Contains("Resume", razorSource);
        Assert.Contains("reloadOnceForRecovery", scriptSource);
        Assert.Contains("sessionStorage", scriptSource);
        Assert.Contains("30 * 1000", scriptSource);
        Assert.Contains("visibilitychange", scriptSource);
        Assert.Contains("resumeCircuit", scriptSource);
    }

    [Fact]
    public void InBookingWarningAndRecoveryPaths_ExposeTableSelectionAndExceptionWarnings()
    {
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBooking.razor.cs"));

        Assert.Contains(
            "Please select a table before confirming.",
            pageSource);
        Assert.Contains(
            "the table you selected is no longer available",
            pageSource,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ShowException(ex)", pageSource);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BrilliantBooking.slnx")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException(
            "Repository root containing BrilliantBooking.slnx was not found.");
    }

    private sealed class TestSessionFeature : ISessionFeature
    {
        public ISession Session { get; set; } = null!;
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values =
            new(StringComparer.Ordinal);

        public Dictionary<string, byte[]> WrittenValues { get; } =
            new(StringComparer.Ordinal);

        public int LoadCount { get; private set; }
        public int CommitCount { get; private set; }

        public string Id { get; } = Guid.NewGuid().ToString();
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _values.Keys;

        public void Clear() => _values.Clear();

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            CommitCount++;
            return Task.CompletedTask;
        }

        public Task LoadAsync(CancellationToken cancellationToken = default)
        {
            LoadCount++;
            return Task.CompletedTask;
        }

        public void Remove(string key) => _values.Remove(key);

        public void Set(string key, byte[] value)
        {
            byte[] copy = value.ToArray();
            _values[key] = copy;
            WrittenValues[key] = copy;
        }

        public bool TryGetValue(string key, out byte[] value)
        {
            if (_values.TryGetValue(key, out byte[]? stored))
            {
                value = stored;
                return true;
            }

            value = Array.Empty<byte>();
            return false;
        }
    }
}
