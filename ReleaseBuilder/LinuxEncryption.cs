using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace Diorama.ReleaseBuilder;

public static class LinuxEncryption
{
    private const string VersionVariable = "CLR_OPENSSL_VERSION_OVERRIDE";
    private const string NewestVersion = "4";

    private static readonly string[] KnownVersions = { "3", "1.1" };

    public static void Prepare()
    {
        if (!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable(VersionVariable) is not null)
            return;

        if (!KnownVersions.Any(IsInstalled) && IsInstalled(NewestVersion))
            SetVariable(VersionVariable, NewestVersion, 1);
    }

    private static bool IsInstalled(string version) => NativeLibrary.TryLoad($"libssl.so.{version}", out _);

    [DllImport("libc", EntryPoint = "setenv")]
    private static extern int SetVariable(string name, string value, int overwrite);
}
