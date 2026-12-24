using System.Linq;
using System.Text;

namespace Diorama;

public static class LineHash
{
    private const ulong Start = 14695981039346656037;
    private const ulong Factor = 1099511628211;

    public static string Get(Statement line, RenamedCharacters renamedCharacters = null)
    {
        return Get(GetContent(line, renamedCharacters));
    }

    public static string Get(MenuChoice choice) => Get("choice " + choice.Text);

    private static string Get(string content)
    {
        ulong hash = Encoding.UTF8.GetBytes(content).Aggregate(Start, (value, next) => unchecked((value ^ next) * Factor));
        return hash.ToString("X16");
    }

    private static string GetContent(Statement line, RenamedCharacters renamedCharacters) => line switch
    {
        DialogueStatement dialogue => $"{renamedCharacters?.GetOriginalName(dialogue.Speaker) ?? dialogue.Speaker} \"{(dialogue.IsThought ? "*" : "")}{dialogue.Text}\"",
        NarrationStatement narration => narration.Text,
        MenuStatement menu => "@menu " + string.Join('\n', menu.Choices.Select(choice => choice.Text)),
        _ => ""
    };
}
