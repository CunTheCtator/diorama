using System.Collections.Generic;

namespace Diorama.ReleaseBuilder;

public sealed record PluginBuild(byte[] Assembly, IReadOnlyList<string> Problems);
