using Data.DAO;
using Data.Exceptions;
using Data.VO.Restaurant;
using System.Xml.Linq;

namespace Business;

public class CuisineBE
{
    private readonly CuisineDAO _dao = new();

    public Task<IList<CuisineVO>> GetList()
        => _dao.GetList();

    internal CuisineVO GetNew(string name)
    {
        return new CuisineVO() { Name = name };
    }

    internal async Task Persist(CuisineVO cuisine)
    {
        await Validation(cuisine);

        await _dao.Persist(cuisine);
    }
    private async Task Validation(CuisineVO cuisine)
    {
        cuisine.Name = cuisine.Name.Trim();
        if (string.IsNullOrWhiteSpace(cuisine.Name))
            throw new AppException(ErrorCode.FieldIsRequired , "name");

        if ((await new CuisineDAO().GetByName(cuisine.Name)) is CuisineVO existCuisine)
            throw new Exception("cuisine is already Exist");
    }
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
