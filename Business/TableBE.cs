using Data.DAO;
using Data.Exceptions;
using Data.VO.Operations;

namespace Business;

public class TableBE
{
    private readonly TableDAO _dao;

    public TableBE()
        : this(new TableDAO())
    {
    }

    public TableBE(TableDAO dao)
    {
        _dao = dao ?? throw new ArgumentNullException(nameof(dao));
    }

    public virtual async Task<TableVO> ChangeStatus(TableVO table, TableVO.TableStatus status)
    {
        if (table is null)
            throw new AppException(ErrorCode.FieldIsRequired, nameof(TableVO));

        if (table.Id == Guid.Empty)
            throw new AppException(ErrorCode.FieldIsRequired, nameof(TableVO.Id));

        if (!Enum.IsDefined(status))
            throw new AppException(ErrorCode.InvalidValue, nameof(TableVO.Status), status);

        table.Status = status;
        await _dao.UpdateStatus(table, status);
        return table;
    }
}
