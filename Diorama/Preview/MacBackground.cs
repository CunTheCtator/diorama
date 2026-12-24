using System;
using System.Runtime.InteropServices;

namespace Diorama;

internal static class MacBackground
{
    private const string Library = "/usr/lib/libobjc.A.dylib";
    private const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";
    private const long HiddenPolicy = 2;

    public static void HideFromDock()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        NativeLibrary.Load(AppKit);
        IntPtr application = Send(GetClass("NSApplication"), GetSelector("sharedApplication"));
        Send(application, GetSelector("setActivationPolicy:"), HiddenPolicy);
    }

    [DllImport(Library, EntryPoint = "objc_getClass")]
    private static extern IntPtr GetClass(string name);

    [DllImport(Library, EntryPoint = "sel_registerName")]
    private static extern IntPtr GetSelector(string name);

    [DllImport(Library, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(Library, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector, long value);
}
