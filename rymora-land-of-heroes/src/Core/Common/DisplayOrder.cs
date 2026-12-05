using System.Globalization;

namespace RymoraLandOfHeroes.Core.Common;

public static class DisplayOrder
{
    public static StringComparer NameComparer { get; } = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    public static IOrderedEnumerable<T> ByName<T>(IEnumerable<T> items, Func<T, string> name) =>
        items.OrderBy(name, NameComparer);

    public static IOrderedEnumerable<T> ByLevel<T>(IEnumerable<T> items, Func<T, int> level, Func<T, string> name) =>
        items.OrderBy(level).ThenBy(name, NameComparer);
}
