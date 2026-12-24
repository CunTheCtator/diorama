using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Diorama;

internal static class Sdl
{
    private const string Library = "SDL2";

    static Sdl()
    {
        NativeLibrary.SetDllImportResolver(typeof(Sdl).Assembly, FindLibrary);
    }

    [DllImport(Library, EntryPoint = "SDL_GetMouseState", CallingConvention = CallingConvention.Cdecl)]
    public static extern uint GetMouseState(out int x, out int y);

    [DllImport(Library, EntryPoint = "SDL_CreateRGBSurfaceWithFormatFrom", CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr CreateSurface(IntPtr pixels, int width, int height, int depth, int pitch, uint format);

    [DllImport(Library, EntryPoint = "SDL_SetWindowIcon", CallingConvention = CallingConvention.Cdecl)]
    public static extern void SetWindowIcon(IntPtr window, IntPtr icon);

    [DllImport(Library, EntryPoint = "SDL_FreeSurface", CallingConvention = CallingConvention.Cdecl)]
    public static extern void FreeSurface(IntPtr surface);

    private static IntPtr FindLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != Library)
            return IntPtr.Zero;

        string fileName = OperatingSystem.IsWindows() ? "SDL2.dll"
            : OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib"
            : "libSDL2-2.0.so.0";

        return NativeLibrary.Load(fileName, assembly, searchPath);
    }
}
