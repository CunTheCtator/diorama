using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Diorama;

public sealed class PluginException : GameFileException
{
    internal PluginCall Call { get; }

    internal PluginException(PluginCall call, Exception problem)
        : base($"{Describe(call)}: {DescribeProblem(problem)}")
    {
        Call = call;
    }

    internal static string DescribeProblem(Exception problem)
    {
        StackFrame frame = new StackTrace(problem, fNeedFileInfo: true).GetFrames()
            .FirstOrDefault(frame => frame.GetFileLineNumber() > 0 && frame.GetMethod()?.DeclaringType?.Assembly != typeof(Plugin).Assembly);

        return frame is null
            ? problem.Message
            : $"{problem.Message} ({Path.GetFileName(frame.GetFileName())}, line {frame.GetFileLineNumber()})";
    }

    private static string Describe(PluginCall call)
    {
        return call.Plugin is not null ? $"The plugin '{call.Plugin.Id}' failed in {call.Action}"
            : call.Replaced is not null ? $"The plugin screen {call.Action} failed"
            : $"A plugin failed in {call.Action}";
    }
}
