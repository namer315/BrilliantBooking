using BrilliantBooking.Components.Controls;
using BrilliantBooking.Services;
using Data.Exceptions;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class StatusFeedbackTests
{
    [Fact]
    public async Task ShowToastSuccess_OwnerStatusCompletion_SetsVisibleSuccessFeedback()
    {
        var sut = new MessageBoxService();

        var task = sut.ShowToastSuccess("Booking status updated.", "Booking");

        Assert.True(sut.IsToastVisible);
        Assert.Equal("Booking", sut.ToastTitle);
        Assert.Equal("Booking status updated.", sut.ToastMessage);
        Assert.Equal(MessageBox.MessageBoxType.Success, sut.ToastType);

        sut.CloseToast();
        await task;
    }

    [Fact]
    public async Task ShowExceptionAsync_BookingStatusChangeAppException_ShowsDangerToast()
    {
        var sut = new MessageBoxService();
        var exception = new AppException(
            ErrorCode.BookingStatusChangeNotAllowed,
            "CheckedIn",
            "Completed");

        var task = sut.ShowExceptionAsync(exception);

        Assert.True(sut.IsToastVisible);
        Assert.Equal("Error", sut.ToastTitle);
        Assert.Equal(MessageBox.MessageBoxType.Danger, sut.ToastType);
        Assert.Contains("cannot be changed", sut.ToastMessage);

        sut.CloseToast();
        var result = await task;
        Assert.Equal(MessageBox.MessageBoxResult.OK, result);
    }
}
