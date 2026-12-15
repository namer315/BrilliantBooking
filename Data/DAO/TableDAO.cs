using Data.VO.Operations;
using NHibernate;

namespace Data.DAO;

public class TableDAO : NHibernateRepository
{
    public virtual async Task<TableVO?> GetTableBy(Guid id)
    {
        IQuery query = Session.CreateQuery(@"
            SELECT table
            FROM TableVO table
            WHERE table.Id = :id
        ")
            .SetParameter("id", id)
            .SetMaxResults(1);

        return await query.UniqueResultAsync<TableVO>();
    }

    public virtual async Task<int> UpdateStatus(TableVO table, TableVO.TableStatus status)
        => await Update(table, nameof(TableVO.Status), status);
}
