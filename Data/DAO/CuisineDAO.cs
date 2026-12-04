using Data.VO.Restaurant;
using NHibernate;

namespace Data.DAO;

public sealed class CuisineDAO : NHibernateRepository
{
    public async Task<IList<CuisineVO>> GetList()
    {
        IQuery query = Session.CreateQuery(@"
            FROM CuisineVO cuisine
            ORDER BY cuisine.Name");

        return await query.ListAsync<CuisineVO>();
    }
}
