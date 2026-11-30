using Data.VO.Restaurant;
using System;
using System.Collections.Generic;
using System.Text;
using static Data.VO.Operations.ArrivalVO;

namespace Data.Search;

public class ArrivalSH : Pagination
{
    public RestaurantVO Restaurant { get; set; }
    public IList<ArrivalStatus> StatusList { get; set; }
}
