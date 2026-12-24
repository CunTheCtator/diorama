using System.Collections.Generic;

namespace Diorama.ReleaseBuilder;

public sealed class NovelProblemException : ReleaseException
{
    public IReadOnlyList<string> Problems { get; }

    public NovelProblemException(IReadOnlyList<string> problems)
        : base("These problems need fixing first:\n" + string.Join('\n', problems))
    {
        Problems = problems;
    }
}
