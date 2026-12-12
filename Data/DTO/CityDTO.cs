using System;

namespace Data.DTO;

public class CityDTO
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public CountryDTO Country { get; set; }
}
public class CountryDTO
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public string CountryCode { get; set; }
}
