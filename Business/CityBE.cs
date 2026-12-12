using Data.DAO;
using Data.VO.Location;

namespace Business;

public class CityBE
{
    private readonly CityDAO _dao = new();

    public Task<CityVO?> GetById(Guid id)
        => _dao.GetById(id);

    public Task<IList<CityVO>> GetByCountry(Guid countryId)
        => _dao.GetByCountry(countryId);

    public Task<CityVO> Persist(CityVO city)
    {
        ArgumentNullException.ThrowIfNull(city);
        ArgumentException.ThrowIfNullOrWhiteSpace(city.Name);
        ArgumentNullException.ThrowIfNull(city.Country);

        return _dao.Merge(city);
    }

    internal CityVO GetNew()
    {
        CityVO city = new CityVO();

        return city;
    }

    public async Task<IList<CityVO>> GetCityListBy(string text)
    {
        return await _dao.GetCityListBy(text);
    }
}
