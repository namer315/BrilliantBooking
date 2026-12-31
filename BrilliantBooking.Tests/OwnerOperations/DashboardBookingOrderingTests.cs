using System.Reflection;
using Data;
using Data.DAO;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Restaurant;
using FluentNHibernate;
using Moq;
using NHibernate;
using NHibernate.Cfg;
using NHibernate.Dialect;
using NHibernate.Driver;

namespace BrilliantBooking.Tests.OwnerOperations;

[Collection(NHibernateStaticSessionTestCollection.Name)]
public sealed class DashboardBookingOrderingTests
{
    [Fact]
    public async Task GetBookingBy_PhoneSearch_CompilesCountAndResultsAgainstMappings()
    {
        var configuration = new Configuration();
        configuration.DataBaseIntegration(database =>
        {
            database.ConnectionString = "Server=localhost;Database=MappingOnly;Integrated Security=true;TrustServerCertificate=true";
            database.Dialect<MsSql2012Dialect>();
            database.Driver<MicrosoftDataSqlClientDriver>();
        });
        configuration.SetProperty("hbm2ddl.keywords", "none");
        var mappings = new PersistenceModel();
        mappings.AddMappingsFromAssembly(typeof(RestaurantMap).Assembly);
        mappings.Configure(configuration);
        using var mappedFactory = configuration.BuildSessionFactory();
        using var mappedSession = mappedFactory.OpenSession();

        var factoryField = typeof(NHibernateSessionFactory).GetField(
            "_sessionFactory", BindingFlags.Static | BindingFlags.NonPublic)!;
        var sessionField = typeof(NHibernateRepository).GetField(
            "_session", BindingFlags.Static | BindingFlags.NonPublic)!;
        var ambient = (AsyncLocal<ISession>)sessionField.GetValue(null)!;
        var previousFactory = factoryField.GetValue(null);
        var previousSession = ambient.Value;
        var session = new Mock<ISession>();
        var factory = new Mock<ISessionFactory>();
        var query = new Mock<IQuery>();
        var transaction = new Mock<ITransaction>();
        var statements = new List<string>();
        factory.SetupGet(value => value.IsClosed).Returns(false);
        session.SetupGet(value => value.IsOpen).Returns(true);
        session.Setup(value => value.BeginTransaction()).Returns(transaction.Object);
        session.Setup(value => value.CreateQuery(It.IsAny<string>()))
            .Callback<string>(hql =>
            {
                mappedSession.CreateQuery(hql);
                statements.Add(hql);
            })
            .Returns(query.Object);
        query.Setup(value => value.UniqueResultAsync<long>(It.IsAny<CancellationToken>())).ReturnsAsync(0L);
        query.Setup(value => value.ListAsync<BookingVO>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<BookingVO>());

        try
        {
            factoryField.SetValue(null, factory.Object);
            ambient.Value = session.Object;
            var search = new BookingSH
            {
                Route = MenuVO.NavigationRoutes.Dashboard,
                Resturant = new RestaurantVO { Id = Guid.NewGuid() },
                Text = " 0712345678 ",
                FromDateTimeUTC = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc),
                ToDateTimeUTC = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                BookingStatusList = new List<BookingVO.BookingStatus> { BookingVO.BookingStatus.Active }
            };

            await new BookingDAO().GetBookingBy(search);

            Assert.Equal(2, statements.Count);
            Assert.All(statements, hql => Assert.Contains("lower(customer.Phone) like :text", hql));
            query.Verify(value => value.SetParameter("text", (object)"%0712345678%"), Times.Exactly(2));
        }
        finally
        {
            ambient.Value = previousSession!;
            factoryField.SetValue(null, previousFactory);
        }
    }

    [Theory]
    [InlineData(MenuVO.NavigationRoutes.Dashboard, "ORDER BY booking.FromDateTimeUTC, booking.Id")]
    [InlineData(MenuVO.NavigationRoutes.Booking, "")]
    [InlineData(MenuVO.NavigationRoutes.Explore, "ORDER BY booking.FromDateTimeUTC DESC , hour(booking.FromDateTimeUTC) , minute(booking.FromDateTimeUTC)")]
    public async Task GetBookingBy_UsesRouteOrderingAndAppliesPagination(
        MenuVO.NavigationRoutes route, string expectedOrder)
    {
        var factoryField = typeof(NHibernateSessionFactory).GetField(
            "_sessionFactory", BindingFlags.Static | BindingFlags.NonPublic)!;
        var sessionField = typeof(NHibernateRepository).GetField(
            "_session", BindingFlags.Static | BindingFlags.NonPublic)!;
        var ambient = (AsyncLocal<ISession>)sessionField.GetValue(null)!;
        var previousFactory = factoryField.GetValue(null);
        var previousSession = ambient.Value;
        var session = new Mock<ISession>();
        var factory = new Mock<ISessionFactory>();
        var query = new Mock<IQuery>();
        var transaction = new Mock<ITransaction>();
        var queries = new List<string>();

        factory.SetupGet(x => x.IsClosed).Returns(false);
        session.SetupGet(x => x.IsOpen).Returns(true);
        session.Setup(x => x.BeginTransaction()).Returns(transaction.Object);
        session.Setup(x => x.CreateQuery(It.IsAny<string>()))
            .Callback<string>(queries.Add)
            .Returns(query.Object);
        query.Setup(x => x.UniqueResultAsync<long>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(12L);
        query.Setup(x => x.ListAsync<BookingVO>(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<BookingVO>());

        try
        {
            factoryField.SetValue(null, factory.Object);
            ambient.Value = session.Object;
            var search = new BookingSH { Route = route, PageNumber = 2, PageSize = 5 };

            await new BookingDAO().GetBookingBy(search);

            Assert.Equal(2, queries.Count);
            Assert.DoesNotContain("ORDER BY", queries[0], StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(expectedOrder))
                Assert.DoesNotContain("ORDER BY", queries[1], StringComparison.OrdinalIgnoreCase);
            else
                Assert.EndsWith(expectedOrder, queries[1].Trim(), StringComparison.Ordinal);
            Assert.Equal(12, search.TotalRecords);
            query.Verify(x => x.SetFirstResult(5), Times.Once);
            query.Verify(x => x.SetMaxResults(5), Times.Once);
        }
        finally
        {
            ambient.Value = previousSession!;
            factoryField.SetValue(null, previousFactory);
        }
    }
}
