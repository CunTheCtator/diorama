using System.Collections.Generic;
using System.Linq;

namespace Diorama;

public sealed class GameProblemsException : GameFileException
{
    private const int MaxShownProblems = 8;

    private GameProblemsException(IReadOnlyList<GameFileException> problems)
        : base(Describe(problems))
    {
    }

    public static void ThrowIfAny(IReadOnlyList<GameFileException> problems)
    {
        if (problems.Count > 0)
            throw problems.Count == 1 ? problems[0] : new GameProblemsException(problems);
    }

    private static string Describe(IReadOnlyList<GameFileException> problems)
    {
        IEnumerable<string> lines = problems.Take(MaxShownProblems).Select(problem => problem.Message);
        int hiddenCount = problems.Count - MaxShownProblems;

        return string.Join('\n', hiddenCount > 0 ? lines.Append($"And {hiddenCount} more") : lines);
    }
}
