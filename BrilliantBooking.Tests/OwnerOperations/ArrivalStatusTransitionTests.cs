using Business;
using Data.DAO;
using Data.Exceptions;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Operations;
using Data.VO.Restaurant;
using Moq;
using static Data.VO.Operations.ArrivalVO;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class ArrivalStatusTransitionTests
{
    [Fact]
    public async Task GetOperationsArrivalsAsync_RequestsAllActiveArrivalsForTheVenue()
    {
        var restaurant = new RestaurantVO { Id = Guid.NewGuid() };
        var arrivals = Enumerable.Range(0, 12)
            .Select(_ => CreateArrival(ArrivalStatus.Seated, new TableVO { Id = Guid.NewGuid() }))
            .ToList();
        ArrivalSH? captured = null;
        var dao = new Mock<ArrivalDAO>();
        dao.Setup(value => value.GetArrivalList(It.IsAny<ArrivalSH>()))
            .Callback<ArrivalSH>(search => captured = search)
            .ReturnsAsync(arrivals);
        var sut = new ArrivalBE(dao.Object, new Mock<BookingBE>().Object);

        var result = await sut.GetOperationsArrivalsAsync(restaurant);

        Assert.Equal(12, result.Count);
        Assert.NotNull(captured);
        Assert.Same(restaurant, captured!.Restaurant);
        Assert.Equal(int.MaxValue, captured.PageSize);
        Assert.Equal(new[] { ArrivalStatus.Arrived, ArrivalStatus.Seated }, captured.StatusList);
    }

    [Fact]
    public async Task ChangeStatus_ArrivedToSeated_SetsSeatedStatusAndPersistsArrival()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Available };
        var arrival = CreateArrival(ArrivalStatus.Arrived, table);
        var dao = new RecordingArrivalDao { ArrivalById = arrival };
        var bookingBe = new Mock<BookingBE>();
        var sut = new ArrivalBE(dao, bookingBe.Object);

        await sut.ChangeStatus(arrival, ArrivalStatus.Seated);

        Assert.Equal(ArrivalStatus.Seated, arrival.Status);
        Assert.Equal(TableVO.TableStatus.Seated, table.Status);
        Assert.Same(arrival, dao.MergedEntity);
        Assert.Equal(1, dao.MergeCount);
    }

    [Fact]
    public async Task ChangeStatus_ArrivedToCancelled_MakesTableAvailableDetachesArrivalAndPersistsBooking()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Seated };
        var booking = new BookingVO { Id = Guid.NewGuid(), Status = BookingVO.BookingStatus.CheckedIn };
        var arrival = CreateArrival(ArrivalStatus.Arrived, table);
        arrival.Booking = booking;
        booking.Arrival = arrival;
        var dao = new RecordingArrivalDao { ArrivalById = arrival };
        var bookingBe = new Mock<BookingBE>();
        bookingBe
            .Setup(be => be.Persist(It.IsAny<BookingVO>()))
            .ReturnsAsync((BookingVO value) => value);
        var sut = new ArrivalBE(dao, bookingBe.Object);

        await sut.ChangeStatus(arrival, ArrivalStatus.Cancelled);

        Assert.Equal(ArrivalStatus.Cancelled, arrival.Status);
        Assert.Equal(TableVO.TableStatus.Available, table.Status);
        Assert.Null(booking.Arrival);
        Assert.Same(arrival, dao.MergedEntity);
        bookingBe.Verify(be => be.Persist(booking), Times.Once);
    }

    [Theory]
    [InlineData(ArrivalStatus.Arrived)]
    [InlineData(ArrivalStatus.Seated)]
    public async Task ChangeStatus_ToCompleted_MakesTableAvailableAndPersistsArrival(
        ArrivalStatus fromStatus)
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Seated };
        var arrival = CreateArrival(fromStatus, table);
        var dao = new RecordingArrivalDao { ArrivalById = arrival };
        var sut = new ArrivalBE(dao, new Mock<BookingBE>().Object);

        await sut.ChangeStatus(arrival, ArrivalStatus.Completed);

        Assert.Equal(ArrivalStatus.Completed, arrival.Status);
        Assert.Equal(TableVO.TableStatus.Available, table.Status);
        Assert.Same(arrival, dao.MergedEntity);
    }

    [Fact]
    public async Task ChangeStatus_SeatedToCancelled_CancelsBookingAndMakesTableAvailable()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Status = TableVO.TableStatus.Seated };
        var booking = new BookingVO { Id = Guid.NewGuid(), Status = BookingVO.BookingStatus.CheckedIn };
        var arrival = CreateArrival(ArrivalStatus.Seated, table);
        arrival.Booking = booking;
        booking.Arrival = arrival;
        var dao = new RecordingArrivalDao { ArrivalById = arrival };
        var bookingBe = new Mock<BookingBE>();
        bookingBe
            .Setup(be => be.Persist(It.IsAny<BookingVO>()))
            .ReturnsAsync((BookingVO value) => value);
        var sut = new ArrivalBE(dao, bookingBe.Object);

        await sut.ChangeStatus(arrival, ArrivalStatus.Cancelled);

        Assert.Equal(ArrivalStatus.Cancelled, arrival.Status);
        Assert.Equal(TableVO.TableStatus.Available, table.Status);
        Assert.Equal(BookingVO.BookingStatus.Cancelled, booking.Status);
        Assert.Same(arrival, dao.MergedEntity);
        bookingBe.Verify(be => be.Persist(booking), Times.Once);
    }

    [Theory]
    [InlineData(ArrivalStatus.Arrived, ArrivalStatus.Expected)]
    [InlineData(ArrivalStatus.Arrived, ArrivalStatus.NoShow)]
    [InlineData(ArrivalStatus.Seated, ArrivalStatus.Arrived)]
    [InlineData(ArrivalStatus.Seated, ArrivalStatus.Seated)]
    [InlineData(ArrivalStatus.Completed, ArrivalStatus.Seated)]
    public async Task ChangeStatus_DisallowedTransition_ThrowsChangeNotAllowed(
        ArrivalStatus fromStatus,
        ArrivalStatus targetStatus)
    {
        var arrival = CreateArrival(fromStatus, new TableVO { Id = Guid.NewGuid(), Name = "T1" });
        var dao = new RecordingArrivalDao { ArrivalById = arrival };
        var sut = new ArrivalBE(dao, new Mock<BookingBE>().Object);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => sut.ChangeStatus(arrival, targetStatus));

        Assert.Equal(ErrorCode.ArrivalStatusChangeNotAllowed, exception.ErrorCode);
        Assert.Equal(0, dao.MergeCount);
    }

    [Fact]
    public void LinkSeatedArrivalsToTables_MatchesByTableIdAndClearsStaleLinks()
    {
        var tableId = Guid.NewGuid();
        var table = new TableVO { Id = tableId, Name = "T1" };
        var unmatchedTable = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T2",
            Arrival = CreateArrival(ArrivalStatus.Seated, new TableVO())
        };
        var seatedArrival = CreateArrival(ArrivalStatus.Seated, new TableVO { Id = tableId });
        var arrivedArrival = CreateArrival(ArrivalStatus.Arrived, new TableVO { Id = unmatchedTable.Id });
        var sut = new ArrivalBE(new RecordingArrivalDao(), new Mock<BookingBE>().Object);

        sut.LinkSeatedArrivalsToTables(
            new List<TableVO> { table, unmatchedTable },
            new List<ArrivalVO> { seatedArrival, arrivedArrival });

        Assert.Same(seatedArrival, table.Arrival);
        Assert.Null(unmatchedTable.Arrival);
    }

    [Fact]
    public void LinkSeatedArrivalsToTables_DuplicateSeatedArrivals_ThrowsBeforeChangingLinks()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1" };
        var existingLink = CreateArrival(ArrivalStatus.Seated, new TableVO { Id = Guid.NewGuid() });
        table.Arrival = existingLink;
        var tableReference = new TableVO { Id = table.Id };
        var sut = new ArrivalBE(new RecordingArrivalDao(), new Mock<BookingBE>().Object);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            sut.LinkSeatedArrivalsToTables(
                new List<TableVO> { table },
                new List<ArrivalVO>
                {
                    CreateArrival(ArrivalStatus.Seated, tableReference),
                    CreateArrival(ArrivalStatus.Seated, new TableVO { Id = table.Id })
                }));

        Assert.Contains(table.Id.ToString(), exception.Message);
        Assert.Same(existingLink, table.Arrival);
    }

    private static ArrivalVO CreateArrival(
        ArrivalStatus status,
        TableVO? arrivalTable)
        => new()
        {
            Id = Guid.NewGuid(),
            Status = status,
            ArrivalTable = arrivalTable!,
            Booking = new BookingVO
            {
                Id = Guid.NewGuid(),
                Status = BookingVO.BookingStatus.CheckedIn
            }
        };

    private sealed class RecordingArrivalDao : ArrivalDAO
    {
        public ArrivalVO? ArrivalById { get; set; }
        public ArrivalVO? MergedEntity { get; private set; }
        public int MergeCount { get; private set; }

        public override Task<ArrivalVO> GetArrivalBy(Guid id)
            => Task.FromResult(ArrivalById!);

        public override Task<IList<ArrivalVO>> GetArrivalList(ArrivalSH search)
            => Task.FromResult<IList<ArrivalVO>>(new List<ArrivalVO>());

        public override Task<T> Merge<T>(T entity)
        {
            MergeCount++;
            MergedEntity = entity as ArrivalVO;
            return Task.FromResult(entity);
        }
    }
}
