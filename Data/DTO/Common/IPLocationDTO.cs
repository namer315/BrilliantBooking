using System;
using System.Collections.Generic;
using System.Text;

namespace Data.DTO.Common;

public class IPLocationDTO
{
    public string Status { get; set; }
    public string CountryCode { get; set; }
    /// <summary>
    /// Gets or sets the continent name.
    /// </summary>
    public string Continent { get; set; }
    /// <summary>
    /// Gets or sets the country name.
    /// </summary>
    public string Country { get; set; }
    /// <summary>
    /// Gets or sets the City / Town name.
    /// </summary>
    public string City { get; set; }
    public string Municipality { get; set; }
    /// <summary>
    /// Gets or sets the Area / District.
    /// </summary>
    public string Area { get; set; }
    /// <summary>
    /// Gets or sets the Subarea / Suburb.
    /// </summary>
    public string Subarea { get; set; }
    /// <summary>
    /// Gets or sets the Street / Road name for the address.
    /// </summary>
    public string Street { get; set; }
    public string Region { get; set; }
    public string RegionName { get; set; }

    public string Zip { get; set; }
    public double Lat { get; set; }
    public double Lon { get; set; }
    public string Timezone { get; set; }
    public string Isp { get; set; }
    public string Query { get; set; }
}
