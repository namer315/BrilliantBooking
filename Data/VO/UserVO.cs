using Data.VO.Customer;
using Data.VO.Restaurant;
using System;
using System.Collections.Generic;
using System.Text;
using static Data.VO.UserVO;

namespace Data.VO;

public class UserVO : EntityBase
{
    public virtual string Name { get; set; } = string.Empty;
    public virtual string Email { get; set; }
    public virtual string Phone { get; set; }

    public virtual string Password { get; set; }

    public virtual UserType Type { get; set; }
    public virtual UserType UserType1 { get; set; }
    /*{ 
         get {
            if(Owner is not null)
            {
                return UserType.Owner;
            }
            else if (Customer is not null)
            {
                return UserType.Client;
            }
            else
                return UserType.Management;
        }
    }*/

    public virtual RestaurantOwnerVO Owner { get; set; }
    public virtual CustomerVO Customer { get; set; }

    //public virtual RestaurantVO Restaurant { get; set; } = null!;

    public enum UserType
    {
        Owner,
        Client,
        Management,
        Public
    }
}

public class UserMap : EntityWithIdMapping<UserVO>
{
    public UserMap()
    {
        Map(x => x.Name).Not.Nullable();
        Map(x => x.Phone).Length(30).Nullable();
        Map(x => x.Email).Not.Nullable().Unique();
        Map(x => x.Password).Not.Nullable();
        Map(x => x.Type);//.Default(((int)UserType.Client).ToString());

        References(x => x.Owner , "Owner").Cascade.Merge().Not.LazyLoad();
        References(x => x.Customer , "Customer").Cascade.Merge().Not.LazyLoad();
    }
}