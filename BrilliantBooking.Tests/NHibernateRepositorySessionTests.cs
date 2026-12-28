using System.Reflection;
using Data;
using Moq;
using NHibernate;

namespace BrilliantBooking.Tests;

[Collection(NHibernateStaticSessionTestCollection.Name)]
public sealed class NHibernateRepositorySessionTests
{
    [Fact]
    public async Task RunWithDedicatedSessionAsync_RestoresAmbientAndDisposesDedicatedSession()
    {
        var factoryField = typeof(NHibernateSessionFactory).GetField(
            "_sessionFactory",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var oldFactory = factoryField.GetValue(null);
        var asyncLocal = GetAmbientSession();
        var oldSession = asyncLocal.Value;

        var previousSession = new Mock<ISession>();
        previousSession.SetupGet(x => x.IsOpen).Returns(true);
        var dedicatedSession = new Mock<ISession>();
        dedicatedSession.SetupGet(x => x.IsOpen).Returns(true);

        var factory = new Mock<ISessionFactory>();
        factory.SetupGet(x => x.IsClosed).Returns(false);
        factory.Setup(x => x.OpenSession()).Returns(dedicatedSession.Object);

        try
        {
            factoryField.SetValue(null, factory.Object);
            asyncLocal.Value = previousSession.Object;

            string result = await NHibernateRepository.RunWithDedicatedSessionAsync(
                async () =>
                {
                    Assert.Same(dedicatedSession.Object, asyncLocal.Value);
                    await Task.Yield();
                    return "completed";
                });

            Assert.Equal("completed", result);
            Assert.Same(previousSession.Object, asyncLocal.Value);
            dedicatedSession.Verify(x => x.Dispose(), Times.Once);
            previousSession.Verify(x => x.Dispose(), Times.Never);
        }
        finally
        {
            asyncLocal.Value = oldSession!;
            factoryField.SetValue(null, oldFactory);
        }
    }

    [Fact]
    public void CloseSession_DisposesAndClearsAmbientSession()
    {
        var asyncLocal = GetAmbientSession();
        var session = new Mock<ISession>();

        asyncLocal.Value = session.Object;

        NHibernateRepository.CloseSession();

        Assert.Null(asyncLocal.Value);
        session.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    public void GetSession_ClosedAmbientSession_IsReplaced()
    {
        var factoryField = typeof(NHibernateSessionFactory).GetField(
            "_sessionFactory",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var oldFactory = factoryField.GetValue(null);
        var asyncLocal = GetAmbientSession();
        var oldSession = asyncLocal.Value;

        var closedSession = new Mock<ISession>();
        closedSession.SetupGet(x => x.IsOpen).Returns(false);

        var replacementSession = new Mock<ISession>();
        replacementSession.SetupGet(x => x.IsOpen).Returns(true);

        var factory = new Mock<ISessionFactory>();
        factory.SetupGet(x => x.IsClosed).Returns(false);
        factory.Setup(x => x.OpenSession()).Returns(replacementSession.Object);

        try
        {
            factoryField.SetValue(null, factory.Object);
            asyncLocal.Value = closedSession.Object;

            var result = NHibernateRepository.GetSession();

            Assert.Same(replacementSession.Object, result);
            Assert.Same(replacementSession.Object, asyncLocal.Value);
            closedSession.Verify(x => x.Dispose(), Times.Once);
        }
        finally
        {
            asyncLocal.Value = oldSession!;
            factoryField.SetValue(null, oldFactory);
        }
    }

    [Fact]
    public void Query_UsesAmbientSessionWithoutDisposingIt()
    {
        var factoryField = typeof(NHibernateSessionFactory).GetField(
            "_sessionFactory",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var oldFactory = factoryField.GetValue(null);
        var asyncLocal = GetAmbientSession();
        var oldSession = asyncLocal.Value;

        var session = new Mock<ISession>();
        session.SetupGet(x => x.IsOpen).Returns(true);

        var query = new Mock<IQuery>();
        query.Setup(x => x.List<Data.VO.Restaurant.RestaurantVO>())
            .Returns(new List<Data.VO.Restaurant.RestaurantVO>());
        session.Setup(x => x.CreateQuery(It.IsAny<string>())).Returns(query.Object);

        var factory = new Mock<ISessionFactory>();
        factory.SetupGet(x => x.IsClosed).Returns(false);

        try
        {
            factoryField.SetValue(null, factory.Object);
            asyncLocal.Value = session.Object;

            var result = new NHibernateRepository().Query<Data.VO.Restaurant.RestaurantVO>("FROM RestaurantVO");

            Assert.Empty(result);
            session.Verify(x => x.Dispose(), Times.Never);
        }
        finally
        {
            asyncLocal.Value = oldSession!;
            factoryField.SetValue(null, oldFactory);
        }
    }

    private static AsyncLocal<ISession> GetAmbientSession()
    {
        var field = typeof(NHibernateRepository).GetField(
            "_session",
            BindingFlags.Static | BindingFlags.NonPublic)!;

        return (AsyncLocal<ISession>)field.GetValue(null)!;
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class NHibernateStaticSessionTestCollection
{
    public const string Name = "NHibernate static session tests";
}
