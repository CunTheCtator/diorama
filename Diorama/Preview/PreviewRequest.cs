using System.Collections.Generic;

namespace Diorama;

public sealed record PreviewRequest(int Id, string FileName, int Line, IReadOnlyDictionary<string, string> Texts, PreviewSample Sample = null);
