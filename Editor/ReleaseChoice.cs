using System.Collections.Generic;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed record ReleaseChoice(IReadOnlyList<ReleasePlatform> Platforms, bool HasInstaller);
