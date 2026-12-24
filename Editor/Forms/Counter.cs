using System.Linq;

namespace Diorama.Editor;

public static class Counter
{
    public static string Describe(params (int Count, string Name)[] counts)
    {
        return string.Join(", ", counts.Where(item => item.Count > 0).Select(item => Describe(item.Count, item.Name)));
    }

    public static string Describe(int count, string name)
    {
        return $"{count} {name}{(count == 1 ? "" : name.EndsWith('s') ? "es" : "s")}";
    }
}
