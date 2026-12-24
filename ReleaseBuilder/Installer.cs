using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class Installer
{
    private static readonly string[] Programs =
    {
        "makensis",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "NSIS", "makensis.exe")
    };

    public static bool IsAvailable => FindProgram() is not null;

    public static string GetProgram()
    {
        return FindProgram() ?? throw new ReleaseException(
            "The installer needs NSIS. To get it: 'brew install makensis' on Mac, 'winget install NSIS.NSIS' on Windows, 'sudo apt install nsis' on Ubuntu.");
    }

    public static string Build(string program, InstallerContent content, string buildDirectory)
    {
        string scriptPath = Path.Combine(buildDirectory, "installer.nsi");
        string iconPath = Path.Combine(buildDirectory, "installer.ico");
        string outputPath = Path.Combine(buildDirectory, content.SetupFileName);
        File.WriteAllBytes(iconPath, content.Icon);
        File.WriteAllText(scriptPath, CreateScript(content, iconPath, outputPath), new UTF8Encoding(true));

        CommandResult result = CommandLine.Run(program, "-V2", scriptPath);

        if (result.ExitCode != 0)
            throw new ReleaseException($"The installer couldn't be built.\n{result.Output}");

        return outputPath;
    }

    private static string FindProgram()
    {
        return Programs.FirstOrDefault(program => CommandLine.Exists(program, "-VERSION"));
    }

    private static string CreateScript(InstallerContent content, string iconPath, string outputPath)
    {
        string title = Escape(content.Title);
        string name = Escape(content.FileName);
        string registryKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{name}";

        return $"""
            Unicode true
            !include "MUI2.nsh"
            Name "{title}"
            OutFile "{Escape(outputPath)}"
            InstallDir "$LOCALAPPDATA\Programs\{name}"
            InstallDirRegKey HKCU "{registryKey}" "InstallLocation"
            RequestExecutionLevel user
            SetCompressor /SOLID lzma
            !define MUI_ICON "{Escape(iconPath)}"
            !define MUI_UNICON "{Escape(iconPath)}"
            !define MUI_FINISHPAGE_RUN "$INSTDIR\{name}.exe"
            !insertmacro MUI_PAGE_DIRECTORY
            !insertmacro MUI_PAGE_COMPONENTS
            !insertmacro MUI_PAGE_INSTFILES
            !insertmacro MUI_PAGE_FINISH
            !insertmacro MUI_UNPAGE_CONFIRM
            !insertmacro MUI_UNPAGE_INSTFILES
            !insertmacro MUI_LANGUAGE "English"
            Section "{title}"
            SectionIn RO
            SetOutPath "$INSTDIR"
            File "{Escape(content.ExePath)}"
            WriteUninstaller "$INSTDIR\Uninstall.exe"
            CreateShortcut "$SMPROGRAMS\{name}.lnk" "$INSTDIR\{name}.exe"
            WriteRegStr HKCU "{registryKey}" "DisplayName" "{title}"
            WriteRegStr HKCU "{registryKey}" "DisplayVersion" "{Escape(content.Version)}"
            WriteRegStr HKCU "{registryKey}" "DisplayIcon" "$INSTDIR\{name}.exe"
            WriteRegStr HKCU "{registryKey}" "InstallLocation" "$INSTDIR"
            WriteRegStr HKCU "{registryKey}" "UninstallString" "$\"$INSTDIR\Uninstall.exe$\""
            WriteRegDWORD HKCU "{registryKey}" "NoModify" 1
            WriteRegDWORD HKCU "{registryKey}" "NoRepair" 1
            SectionEnd
            Section "Desktop shortcut"
            CreateShortcut "$DESKTOP\{name}.lnk" "$INSTDIR\{name}.exe"
            SectionEnd
            Section "Uninstall"
            Delete "$INSTDIR\{name}.exe"
            Delete "$INSTDIR\Uninstall.exe"
            RMDir "$INSTDIR"
            Delete "$SMPROGRAMS\{name}.lnk"
            Delete "$DESKTOP\{name}.lnk"
            DeleteRegKey HKCU "{registryKey}"
            SectionEnd
            """;
    }

    private static string Escape(string text) => text.Replace("$", "$$").Replace("\"", "$\\\"");
}
