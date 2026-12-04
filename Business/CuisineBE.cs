using Data.DAO;
using Data.VO.Restaurant;

namespace Business;

public class CuisineBE
{
    private readonly CuisineDAO _dao = new();

    public Task<IList<CuisineVO>> GetList()
        => _dao.GetList();
}
