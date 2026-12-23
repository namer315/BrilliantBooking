using Business;
using Data.DAO;
using Data.Exceptions;
using Data.Search;
using Data.VO;
using Data.VO.Booking;
using Data.VO.Operations;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class BookingStatusTransitionTests
{
    [Fact]
    public async Task ChangeBookingStatus_ActiveToCheckedIn_CreatesArrivedArrivalAndPersistsBooking()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T1", Capacity = 4 };
        var booking = CreateBooking(BookingVO.BookingStatus.Active, table);
        booking.GuestCount = 3;
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);
        var before = DateTime.UtcNow;

        await sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn);

        var after = DateTime.UtcNow;
        Assert.Equal(BookingVO.BookingStatus.CheckedIn, booking.Status);
        Assert.NotNull(booking.Arrival);
        Assert.Same(booking, booking.Arrival!.Booking);
        Assert.Same(table, booking.Arrival.ArrivalTable);
        Assert.Equal(3, booking.Arrival.PartySize);
        Assert.Equal(Data.VO.Operations.ArrivalVO.ArrivalStatus.Arrived, booking.Arrival.Status);
        Assert.InRange(booking.Arrival.FromDateTimeUTC, before, after);
        Assert.Same(booking, sut.PersistedBooking);
    }

    [Fact]
    public async Task ChangeBookingStatus_ActiveToCancelled_PersistsCancelledStatus()
    {
        var booking = CreateBooking(BookingVO.BookingStatus.Active);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        await sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.Cancelled);

        Assert.Equal(BookingVO.BookingStatus.Cancelled, booking.Status);
        var update = Assert.Single(dao.Updates);
        Assert.Same(booking, update.Entity);
        Assert.Equal(nameof(BookingVO.Status), update.FieldName);
        Assert.Equal(BookingVO.BookingStatus.Cancelled, update.NewValue);
    }

    [Fact]
    public async Task ChangeBookingStatus_ActiveCancellation_PersistsStatusAndReleasesTable()
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T2",
            Capacity = 4,
            Status = TableVO.TableStatus.Reserved
        };
        var booking = CreateBooking(BookingVO.BookingStatus.Active, table);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        await sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.Cancelled);

        Assert.Equal(BookingVO.BookingStatus.Cancelled, booking.Status);
        Assert.Equal(TableVO.TableStatus.Available, table.Status);
        Assert.Contains(
            dao.Updates,
            update => update.Entity == booking
                   && update.FieldName == nameof(BookingVO.Status)
                   && Equals(update.NewValue, BookingVO.BookingStatus.Cancelled));
        Assert.Contains(
            dao.Updates,
            update => update.Entity == table
                   && update.FieldName == nameof(TableVO.Status)
                   && Equals(update.NewValue, TableVO.TableStatus.Available));
    }

    [Theory]
    [InlineData(BookingVO.BookingStatus.Completed)]
    [InlineData(BookingVO.BookingStatus.Cancelled)]
    public async Task ChangeBookingStatus_CheckedInToTerminalStatus_PersistsRequestedStatus(
        BookingVO.BookingStatus targetStatus)
    {
        var booking = CreateBooking(BookingVO.BookingStatus.CheckedIn);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        await sut.ChangeBookingStatus(booking, targetStatus);

        Assert.Equal(targetStatus, booking.Status);
        var update = Assert.Single(dao.Updates);
        Assert.Equal(nameof(BookingVO.Status), update.FieldName);
        Assert.Equal(targetStatus, update.NewValue);
    }

    [Fact]
    public async Task ChangeBookingStatus_CancelledFutureToCheckedIn_RestoresActiveThenCreatesArrival()
    {
        var table = new TableVO { Id = Guid.NewGuid(), Name = "T2" };
        var booking = CreateBooking(BookingVO.BookingStatus.Cancelled, table);
        booking.ToDateTimeUTC = DateTime.UtcNow.AddHours(2);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        await sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn);

        Assert.Equal(BookingVO.BookingStatus.CheckedIn, booking.Status);
        Assert.NotNull(booking.Arrival);
        Assert.Same(table, booking.Arrival!.ArrivalTable);
        Assert.Contains(
            dao.Updates,
            update => update.FieldName == nameof(BookingVO.Status)
                   && Equals(update.NewValue, BookingVO.BookingStatus.Active));
        Assert.Same(booking, sut.PersistedBooking);
    }

    [Fact]
    public async Task ChangeBookingStatus_CancelledPastToCheckedIn_ThrowsChangeNotAllowed()
    {
        var booking = CreateBooking(BookingVO.BookingStatus.Cancelled);
        booking.ToDateTimeUTC = DateTime.UtcNow.AddHours(-1);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn));

        Assert.Equal(ErrorCode.BookingStatusChangeNotAllowed, exception.ErrorCode);
        Assert.Equal(BookingVO.BookingStatus.Cancelled, booking.Status);
        Assert.Empty(dao.Updates);
    }

    [Theory]
    [InlineData(BookingVO.BookingStatus.Active, BookingVO.BookingStatus.Completed)]
    [InlineData(BookingVO.BookingStatus.CheckedIn, BookingVO.BookingStatus.CheckedIn)]
    [InlineData(BookingVO.BookingStatus.Completed, BookingVO.BookingStatus.Cancelled)]
    [InlineData(BookingVO.BookingStatus.Past, BookingVO.BookingStatus.CheckedIn)]
    public async Task ChangeBookingStatus_DisallowedTransition_ThrowsChangeNotAllowed(
        BookingVO.BookingStatus fromStatus,
        BookingVO.BookingStatus targetStatus)
    {
        var booking = CreateBooking(fromStatus);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => sut.ChangeBookingStatus(booking, targetStatus));

        Assert.Equal(ErrorCode.BookingStatusChangeNotAllowed, exception.ErrorCode);
        Assert.Empty(dao.Updates);
    }

    [Theory]
    [InlineData(BookingVO.BookingStatus.Active, BookingVO.BookingStatus.CheckedIn, true)]
    [InlineData(BookingVO.BookingStatus.Active, BookingVO.BookingStatus.Cancelled, true)]
    [InlineData(BookingVO.BookingStatus.Active, BookingVO.BookingStatus.Completed, false)]
    [InlineData(BookingVO.BookingStatus.CheckedIn, BookingVO.BookingStatus.Completed, true)]
    [InlineData(BookingVO.BookingStatus.CheckedIn, BookingVO.BookingStatus.Cancelled, true)]
    [InlineData(BookingVO.BookingStatus.CheckedIn, BookingVO.BookingStatus.CheckedIn, false)]
    [InlineData(BookingVO.BookingStatus.Cancelled, BookingVO.BookingStatus.CheckedIn, true)]
    [InlineData(BookingVO.BookingStatus.Cancelled, BookingVO.BookingStatus.Cancelled, false)]
    [InlineData(BookingVO.BookingStatus.Completed, BookingVO.BookingStatus.Cancelled, false)]
    [InlineData(BookingVO.BookingStatus.Past, BookingVO.BookingStatus.CheckedIn, false)]
    public void CanChangeBookingStatus_SourceAndTarget_ReturnsBulkCompatibility(
        BookingVO.BookingStatus fromStatus,
        BookingVO.BookingStatus targetStatus,
        bool expected)
    {
        var booking = CreateBooking(fromStatus);
        if (fromStatus == BookingVO.BookingStatus.Cancelled)
        {
            booking.ToDateTimeUTC = DateTime.UtcNow.AddHours(2);
        }
        var sut = new BookingBE(new BookingDAO());

        Assert.Equal(expected, sut.CanChangeBookingStatus(booking, targetStatus));
    }

    [Fact]
    public void CanChangeBookingStatus_CancelledPastBooking_DisallowsCheckIn()
    {
        var booking = CreateBooking(BookingVO.BookingStatus.Cancelled);
        booking.ToDateTimeUTC = DateTime.UtcNow.AddHours(-1);
        var sut = new BookingBE(new BookingDAO());

        Assert.False(sut.CanChangeBookingStatus(
            booking,
            BookingVO.BookingStatus.CheckedIn));
    }

    [Fact]
    public async Task ChangeBookingStatus_ActiveCheckedInWithoutTable_ThrowsRequiredTable()
    {
        var booking = CreateBooking(BookingVO.BookingStatus.Active, bookingTable: null);
        var dao = new RecordingBookingDao { BookingById = booking };
        var sut = new RecordingBookingBe(dao);

        var exception = await Assert.ThrowsAsync<AppException>(
            () => sut.ChangeBookingStatus(booking, BookingVO.BookingStatus.CheckedIn));

        Assert.Equal(ErrorCode.FieldIsRequired, exception.ErrorCode);
        Assert.Null(sut.PersistedBooking);
    }

    private static BookingVO CreateBooking(
        BookingVO.BookingStatus status,
        TableVO? bookingTable = null)
        => new()
        {
            Id = Guid.NewGuid(),
            Status = status,
            GuestCount = 2,
            BookingTable = bookingTable!,
            FromDateTimeUTC = DateTime.UtcNow,
            ToDateTimeUTC = DateTime.UtcNow.AddHours(2),
            TimeZoneInfo = TimeZoneInfo.Utc
        };

    private sealed class RecordingBookingBe : BookingBE
    {
        public RecordingBookingBe(BookingDAO dao)
            : base(dao)
        {
        }

        public BookingVO? PersistedBooking { get; private set; }

        public override Task<BookingVO> Persist(BookingVO booking)
        {
            PersistedBooking = booking;
            return Task.FromResult(booking);
        }
    }

    private sealed class RecordingBookingDao : BookingDAO
    {
        public BookingVO? BookingById { get; set; }
        public IList<BookingVO> SearchResults { get; set; } = new List<BookingVO>();
        public List<UpdateRecord> Updates { get; } = new();
        public int MergeCount { get; private set; }

        public override Task<BookingVO> GetBookingBy(Guid id)
            => Task.FromResult(BookingById!);

        public override Task<IList<BookingVO>> GetBookingBy(BookingSH search)
            => Task.FromResult(SearchResults);

        public override Task<T> Merge<T>(T entity)
        {
            MergeCount++;
            return Task.FromResult(entity);
        }

        public override Task<int> Update<T>(
            T entity,
            string fieldName,
            object newValue,
            CancellationToken cancellationToken = default)
        {
            Updates.Add(new UpdateRecord(entity, fieldName, newValue));
            return Task.FromResult(1);
        }

        public sealed record UpdateRecord(EntityBase Entity, string FieldName, object NewValue);
    }
}
