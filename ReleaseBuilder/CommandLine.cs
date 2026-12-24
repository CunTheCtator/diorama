using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Diorama.ReleaseBuilder;

public sealed record CommandResult(int ExitCode, string Output);

public static class CommandLine
{
    public static CommandResult Run(string program, params string[] arguments)
    {
        return Run(new ProcessStartInfo(program, arguments));
    }

    public static ProcessStartInfo StartSelf(IEnumerable<string> arguments)
    {
        string program = Environment.ProcessPath;

        return new ProcessStartInfo(program, Path.GetFileNameWithoutExtension(program) == "dotnet"
            ? arguments.Prepend(Environment.GetCommandLineArgs()[0])
            : arguments);
    }

    public static CommandResult Run(ProcessStartInfo startInfo)
    {
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        using Process process = Process.Start(startInfo);
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return new CommandResult(process.ExitCode, (output + errors.Result).Trim());
    }

    public static bool Exists(string program, string argument)
    {
        try
        {
            return Run(program, argument).ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
