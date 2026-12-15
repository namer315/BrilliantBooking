using Business;
using Data.DAO;
using Data.Exceptions;
using Data.VO.Operations;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class TableStatusTransitionTests
{
    [Theory]
    [InlineData(TableVO.TableStatus.Available)]
    [InlineData(TableVO.TableStatus.Selected)]
    [InlineData(TableVO.TableStatus.Reserved)]
    [InlineData(TableVO.TableStatus.Seated)]
    public async Task ChangeStatus_PersistsRequestedStatus(TableVO.TableStatus targetStatus)
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "Window 4",
            Status = TableVO.TableStatus.Available
        };
        var dao = new RecordingTableDao();
        var sut = new TableBE(dao);

        var result = await sut.ChangeStatus(table, targetStatus);

        Assert.Same(table, result);
        Assert.Equal(targetStatus, table.Status);
        Assert.Equal(targetStatus, dao.Status);
        Assert.Same(table, dao.Table);
    }

    [Fact]
    public async Task ChangeStatus_MissingTableId_ThrowsRequiredTable()
    {
        var sut = new TableBE(new RecordingTableDao());

        var exception = await Assert.ThrowsAsync<AppException>(
            () => sut.ChangeStatus(new TableVO { Name = "T1" }, TableVO.TableStatus.Seated));

        Assert.Equal(ErrorCode.FieldIsRequired, exception.ErrorCode);
    }

    [Fact]
    public async Task ChangeStatus_InvalidStatus_ThrowsInvalidValue()
    {
        var table = new TableVO
        {
            Id = Guid.NewGuid(),
            Name = "T1"
        };
        var sut = new TableBE(new RecordingTableDao());

        var exception = await Assert.ThrowsAsync<AppException>(
            () => sut.ChangeStatus(table, (TableVO.TableStatus)999));

        Assert.Equal(ErrorCode.InvalidValue, exception.ErrorCode);
        Assert.Equal(TableVO.TableStatus.Available, table.Status);
    }

    private sealed class RecordingTableDao : TableDAO
    {
        public TableVO? Table { get; private set; }
        public TableVO.TableStatus? Status { get; private set; }

        public override Task<int> UpdateStatus(TableVO table, TableVO.TableStatus status)
        {
            Table = table;
            Status = status;
            return Task.FromResult(1);
        }
    }
}
