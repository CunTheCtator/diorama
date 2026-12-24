using System.Collections.Generic;
using System.Linq;

namespace Diorama.ReleaseBuilder;

public sealed class DatabaseTable
{
    private readonly List<object[]> _rows = new();

    public string Name { get; }
    public IReadOnlyList<DatabaseColumn> Columns { get; }
    public IReadOnlyList<object[]> Rows => _rows;

    public DatabaseTable(string name, params string[] columns)
    {
        Name = name;
        Columns = columns.Select(DatabaseColumn.Parse).ToArray();
    }

    public DatabaseTable Add(params object[] values)
    {
        _rows.Add(values);
        return this;
    }
}
