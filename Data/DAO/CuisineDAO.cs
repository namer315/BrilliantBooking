using Data.VO.Restaurant;
using NHibernate;

namespace Data.DAO;

public sealed class CuisineDAO : NHibernateRepository
{
    public async Task<CuisineVO?> GetByName(string name)
    {
        IQuery query = Session.CreateQuery(@"
            FROM CuisineVO cuisine
            WHERE lower(cuisine.Name) = :name")
            .SetParameter("name", name.Trim().ToLowerInvariant())
            .SetMaxResults(1);

        return await query.UniqueResultAsync<CuisineVO>();
    }

    public async Task<IList<CuisineVO>> GetList()
    {
        IQuery query = Session.CreateQuery(@"
            FROM CuisineVO cuisine
            ORDER BY cuisine.Name");

        return await query.ListAsync<CuisineVO>();
    }
}
