using Data.DAO;
using Data.VO.Restaurant;

namespace Business;

public class CuisineBE
{
    private readonly CuisineDAO _dao = new();

    public Task<IList<CuisineVO>> GetList()
        => _dao.GetList();

    //public async Task<CuisineVO> Create(string name)
    //{
    //    ArgumentException.ThrowIfNullOrWhiteSpace(name);

    //    string normalizedName = name.Trim();
    //    if (await _dao.GetByName(normalizedName) is not null)
    //    {
    //        throw new InvalidOperationException("A cuisine with this name already exists.");
    //    }

    //    CuisineVO cuisine = new() { Name = normalizedName };
    //    await _dao.Persist(cuisine);
    //    return cuisine;
    //}
}
