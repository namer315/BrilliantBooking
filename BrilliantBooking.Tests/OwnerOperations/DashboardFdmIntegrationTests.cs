using Data;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Restaurant;
using FDM;
using Microsoft.Data.SqlClient;
using Xunit;

namespace BrilliantBooking.Tests.OwnerOperations;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DashboardFdmTestCollection : ICollectionFixture<DashboardFdmTestDatabase>
{
    public const string Name = "Dashboard FDM SQL Server integration tests";
}

[Collection(DashboardFdmTestCollection.Name)]
public sealed class DashboardFdmIntegrationTests
{
    private readonly DashboardFDM _fdm = new();

    [SqlServerFact]
    public async Task GetBookingList_ReturnsNoBookingsFromFreshDatabase()
    {
        var bookings = await _fdm.GetBookingList(new BookingSH
        {
            Route = MenuVO.NavigationRoutes.Dashboard
        });

        Assert.Empty(bookings);
    }

    [SqlServerFact]
    public async Task GetBookingSummary_ReturnsEmptyCountsFromFreshDatabase()
    {
        var summary = await _fdm.GetBookingSummary(
            new List<BookingVO>(),
            new BookingSH { Route = MenuVO.NavigationRoutes.Dashboard });

        Assert.Equal(0, summary.TotalBookings);
        Assert.Equal(0, summary.ExpectedGuests);
        Assert.Empty(summary.NextTwoHours);
    }

    [SqlServerFact]
    public async Task GetFloorAndArrivalLists_ReturnNoRowsForUnknownRestaurant()
    {
        var restaurant = new RestaurantVO { Id = Guid.NewGuid() };

        Assert.Empty(await _fdm.GetFloorListBy(restaurant));
        Assert.Empty(await _fdm.GetArrivalList(restaurant));
    }

    [SqlServerFact]
    public void CanChangeBookingStatus_UsesRealBusinessRules()
    {
        var booking = new BookingVO { Status = BookingVO.BookingStatus.Active };

        Assert.True(_fdm.CanChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn));
        Assert.False(_fdm.CanChangeBookingStatus(booking, BookingVO.BookingStatus.Completed));
    }
}

public sealed class DashboardFdmTestDatabase : IAsyncLifetime
{
    public const string AdminConnectionStringVariable = "BRILLIANTBOOKING_TEST_ADMIN_CONNECTION_STRING";

    private string? _adminConnectionString;
    private string? _databaseName;
    private NHibernateSessionFactory? _sessionFactory;

    public async Task InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable(AdminConnectionStringVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        _adminConnectionString = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString;
        _databaseName = $"BrilliantBookingTest_{Guid.NewGuid():N}";

        await ExecuteAdminCommandAsync($"CREATE DATABASE [{_databaseName}]");

        try
        {
            var testConnectionString = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = _databaseName
            }.ConnectionString;
            _sessionFactory = new NHibernateSessionFactory(testConnectionString);
        }
        catch
        {
            await DropDatabaseAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        NHibernateRepository.CloseSession();
        _sessionFactory?.Dispose();
        await DropDatabaseAsync();
    }

    private async Task DropDatabaseAsync()
    {
        if (_adminConnectionString is null || _databaseName is null)
            return;

        var quotedDatabaseName = _databaseName.Replace("]", "]]", StringComparison.Ordinal);
        await ExecuteAdminCommandAsync(
            $"IF DB_ID(N'{_databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{quotedDatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{quotedDatabaseName}]; END");
    }

    private async Task ExecuteAdminCommandAsync(string commandText)
    {
        await using var connection = new SqlConnection(_adminConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(DashboardFdmTestDatabase.AdminConnectionStringVariable)))
        {
            Skip = $"Set {DashboardFdmTestDatabase.AdminConnectionStringVariable} to a SQL Server admin connection string to run isolated database integration tests.";
        }
    }
}
