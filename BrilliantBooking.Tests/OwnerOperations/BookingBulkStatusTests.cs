using Business;
using Data.DAO;
using Data.Exceptions;
using Data.VO.Booking;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class BookingBulkStatusTests
{
    [Fact]
    public async Task ChangeBookingStatuses_MixedTransitions_ReturnsSuccessAndFailureCounts()
    {
        var success = new BookingVO
        {
            Id = Guid.NewGuid(),
            Reference = "BB-SUCCESS",
            Status = BookingVO.BookingStatus.Active
        };
        var failure = new BookingVO
        {
            Id = Guid.NewGuid(),
            Reference = "BB-FAIL",
            Status = BookingVO.BookingStatus.Completed
        };
        var sut = new RecordingBulkBookingBe(success.Id);

        var result = await sut.ChangeBookingStatuses(
            new List<BookingVO> { success, failure },
            BookingVO.BookingStatus.Cancelled);

        Assert.Equal(1, result.SuccessCount);
        Assert.Equal(1, result.FailureCount);
        var error = Assert.Single(result.Errors);
        Assert.Contains("BB-FAIL", error);
        Assert.Contains("cannot be changed", error);
    }

    [Fact]
    public async Task ChangeBookingStatuses_EmptySelection_ReturnsZeroCounts()
    {
        var sut = new RecordingBulkBookingBe(Guid.NewGuid());

        var result = await sut.ChangeBookingStatuses(
            new List<BookingVO>(),
            BookingVO.BookingStatus.Cancelled);

        Assert.Equal(0, result.SuccessCount);
        Assert.Equal(0, result.FailureCount);
        Assert.Empty(result.Errors);
    }

    private sealed class RecordingBulkBookingBe : BookingBE
    {
        private readonly Guid _successfulId;

        public RecordingBulkBookingBe(Guid successfulId)
            : base(new BookingDAO())
        {
            _successfulId = successfulId;
        }

        public override Task ChangeBookingStatus(
            BookingVO booking,
            BookingVO.BookingStatus status)
        {
            if (booking.Id == _successfulId)
            {
                booking.Status = status;
                return Task.CompletedTask;
            }

            throw new AppException(
                ErrorCode.BookingStatusChangeNotAllowed,
                booking.Status,
                status);
        }
    }
}
