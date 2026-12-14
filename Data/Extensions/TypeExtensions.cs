using System;
using System.Collections.Generic;
using System.Text;

namespace Data.Extensions;

public static class TypeExtensions
{
    public static T EntityClone<T>(this T obj)
    {
        var inst = obj.GetType().GetMethod("MemberwiseClone" , System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        return (T)inst?.Invoke(obj , null);
    }
}
