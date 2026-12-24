using System;
using System.Runtime.InteropServices;

namespace Diorama;

internal static class NativeLibraries
{
    private static readonly string[] WindowsNames = { "SDL2.dll", "openal.dll" };
    private static readonly string[] LinuxNames = { "libSDL2-2.0.so.0", "libopenal.so" };

    public static void Load()
    {
        if (OperatingSystem.IsMacOS())
            return;

        foreach (string name in OperatingSystem.IsWindows() ? WindowsNames : LinuxNames)
            NativeLibrary.TryLoad(name, typeof(NativeLibraries).Assembly, null, out _);
    }
}
