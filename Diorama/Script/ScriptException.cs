namespace Diorama;

public sealed class ScriptException : GameFileException
{
    public string FileName { get; }
    public int Line { get; }

    public ScriptException(string fileName, int line, string message)
        : base($"{fileName}, line {line}: {message}")
    {
        FileName = fileName;
        Line = line;
    }
}
