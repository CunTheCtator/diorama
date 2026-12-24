namespace Diorama;

public sealed class Variable
{
    private readonly VariableStore _variables;

    public string Name { get; }
    public object Value => _variables.Get(Name);

    public Variable(VariableStore variables, string name)
    {
        _variables = variables;
        Name = name;
    }

    public void Set(double value) => _variables.Set(Name, value);

    public void Set(bool value) => _variables.Set(Name, value);

    public void Set(string value) => _variables.Set(Name, value);
}
