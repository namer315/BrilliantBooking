using Business;
using Data.DTO.Common;
using Data.Search;
using Data.VO.Location;
using System;
using System.Collections.Generic;
using System.Text;

namespace FDM;

public class SiteFDM
{

    public async Task<CityVO> GetCityBy(GeoLocationDTO geoLocation)
        => await new CountryBE().GetCityBy(geoLocation);

    public async Task<IList<CityVO>> GetCityBy(LocationSH search)
        => await new CityBE().GetCityListBy(search.Text);
}
