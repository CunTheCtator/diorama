namespace Diorama;

public static class ScriptLoader
{
    public static Script Load(GameFiles files, RenamedCharacters renamedCharacters = null)
    {
        var reader = new ScriptReader(files);
        GameProblemsException.ThrowIfAny(reader.Problems);

        return new Script(reader.Labels, renamedCharacters);
    }
}
