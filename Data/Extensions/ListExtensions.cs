using Data.Localization;
using Data.VO;
using System;
using System.Collections.Generic;
using System.Text;

namespace Data.Extensions;

public static class ListExtensions
{
    public static void AddAllPlaceholder<T>(this IList<T> entityList) where T : EntityBaseWithName, new()
    {
        ArgumentNullException.ThrowIfNull(entityList);
        entityList.Insert(0 , new T()
        {
            Name = Resources.All
        });
    }
}
