using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class InstallerPackage
{
    private const string Maker = "Diorama";
    private const string ProgramKey = "Program";
    private const string FolderKey = "ProgramFolder";
    private const string FeatureKey = "Main";
    private const string IconKey = "ProgramIcon.ico";
    private const string CabinetName = "program.cab";
    private const string OldVersionKey = "OLDVERSION";
    private const int Is64Bit = 256;
    private const int IncludesFirstVersion = 256;
    private const int IsCompressed = 16384;

    private static readonly (string Name, int Number)[] SetupActions =
    {
        ("FindRelatedProducts", 25), ("ValidateProductID", 700), ("CostInitialize", 800), ("FileCost", 900), ("CostFinalize", 1000)
    };

    private static readonly (string Name, int Number)[] InstallActions =
    {
        ("InstallValidate", 1400), ("RemoveExistingProducts", 1450), ("InstallInitialize", 1500), ("ProcessComponents", 1600),
        ("UnpublishFeatures", 1800), ("RemoveShortcuts", 3200), ("RemoveFiles", 3500), ("InstallFiles", 4000),
        ("CreateShortcuts", 4500), ("RegisterUser", 6000), ("RegisterProduct", 6100), ("PublishFeatures", 6300),
        ("PublishProduct", 6400), ("InstallFinalize", 6600)
    };

    private static readonly (string Name, int Number)[] AdminActions =
    {
        ("CostInitialize", 800), ("FileCost", 900), ("CostFinalize", 1000), ("InstallValidate", 1400), ("InstallInitialize", 1500),
        ("InstallAdminPackage", 3900), ("InstallFiles", 4000), ("InstallFinalize", 6600)
    };

    public static void Write(string path, InstallerContent content, byte[] program)
    {
        DatabaseTable[] tables =
        {
            CreateProperties(content),
            new DatabaseTable("Directory", "Directory s72 key", "Directory_Parent S72", "DefaultDir l255")
                .Add("TARGETDIR", null, "SourceDir")
                .Add("ProgramFiles64Folder", "TARGETDIR", ".")
                .Add("ProgramMenuFolder", "TARGETDIR", ".")
                .Add(FolderKey, "ProgramFiles64Folder", $"APP|{content.FileName}"),
            new DatabaseTable(
                    "Component",
                    "Component s72 key", "ComponentId S38", "Directory_ s72", "Attributes i2", "Condition S255", "KeyPath S72")
                .Add(ProgramKey, CreateIdentifier("component", content.Title), FolderKey, Is64Bit, null, ProgramKey),
            new DatabaseTable(
                    "File",
                    "File s72 key", "Component_ s72", "FileName l255", "FileSize i4",
                    "Version S72", "Language S20", "Attributes I2", "Sequence i4")
                .Add(ProgramKey, ProgramKey, $"APP.EXE|{content.FileName}.exe", program.Length, null, null, IsCompressed, 1),
            new DatabaseTable(
                    "Media",
                    "DiskId i2 key", "LastSequence i4", "DiskPrompt L64", "Cabinet S255", "VolumeLabel S32", "Source S72")
                .Add(1, 1, null, "#" + CabinetName, null, null),
            new DatabaseTable(
                    "Feature",
                    "Feature s38 key", "Feature_Parent S38", "Title L64", "Description L255",
                    "Display I2", "Level i2", "Directory_ S72", "Attributes i2")
                .Add(FeatureKey, null, content.Title, null, 1, 1, FolderKey, 0),
            new DatabaseTable("FeatureComponents", "Feature_ s38 key", "Component_ s72 key").Add(FeatureKey, ProgramKey),
            new DatabaseTable(
                    "Shortcut",
                    "Shortcut s72 key", "Directory_ s72", "Name l128", "Component_ s72", "Target s72", "Arguments S255",
                    "Description L255", "Hotkey I2", "Icon_ S72", "IconIndex I2", "ShowCmd I2", "WkDir S72")
                .Add(
                    "StartMenu", "ProgramMenuFolder", $"APP|{content.FileName}", ProgramKey, $"[#{ProgramKey}]", null,
                    null, null, null, null, null, FolderKey),
            new DatabaseTable("Icon", "Name s72 key", "Data v0").Add(IconKey, 1),
            new DatabaseTable(
                    "Upgrade",
                    "UpgradeCode s38 key", "VersionMin S20 key", "VersionMax S20 key", "Language S255 key",
                    "Attributes i4 key", "Remove S255", "ActionProperty s72")
                .Add(GetProductFamily(content), "0.0.0", null, null, IncludesFirstVersion, null, OldVersionKey),
            CreateSequence("InstallUISequence", SetupActions.Append(("ExecuteAction", 1300))),
            CreateSequence("InstallExecuteSequence", SetupActions.Concat(InstallActions)),
            CreateSequence("AdminUISequence", SetupActions.Skip(2).Append(("ExecuteAction", 1300))),
            CreateSequence("AdminExecuteSequence", AdminActions)
        };

        InstallerDatabase.Write(path, tables, PackageSummary.Create(content.Title, Maker), new[]
        {
            new PackedFile(CabinetName, CabinetFile.Create(ProgramKey, program)),
            new PackedFile($"Icon.{IconKey}", content.Icon)
        });
    }

    private static DatabaseTable CreateProperties(InstallerContent content)
    {
        return new DatabaseTable("Property", "Property s72 key", "Value l0")
            .Add("ProductName", content.Title)
            .Add("ProductVersion", GetVersion(content.Version))
            .Add("ProductCode", FormatIdentifier(Guid.NewGuid()))
            .Add("ProductLanguage", "1033")
            .Add("Manufacturer", Maker)
            .Add("UpgradeCode", GetProductFamily(content))
            .Add("SecureCustomProperties", OldVersionKey)
            .Add("REINSTALLMODE", "amus")
            .Add("ALLUSERS", "1")
            .Add("ARPPRODUCTICON", IconKey)
            .Add("ARPNOMODIFY", "1")
            .Add("ARPNOREPAIR", "1");
    }

    private static DatabaseTable CreateSequence(string name, IEnumerable<(string Name, int Number)> actions)
    {
        var table = new DatabaseTable(name, "Action s72 key", "Condition S255", "Sequence I2");

        foreach ((string action, int number) in actions)
            table.Add(action, null, number);

        return table;
    }

    private static string GetVersion(string version)
    {
        int[] limits = { 255, 255, 65535 };
        string[] parts = version.Split('.', '-', ' ', '+');

        return string.Join('.', limits.Select((limit, index) => GetNumber(parts.ElementAtOrDefault(index) ?? "", limit)));
    }

    private static int GetNumber(string part, int limit)
    {
        string digits = string.Concat(part.TakeWhile(char.IsAsciiDigit));

        if (digits.Length == 0)
            return 0;

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? Math.Min(number, limit) : limit;
    }

    private static string GetProductFamily(InstallerContent content) => CreateIdentifier("product", content.Title);

    private static string CreateIdentifier(string kind, string title)
    {
        return FormatIdentifier(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"diorama {kind} {title}"))[..16]));
    }

    private static string FormatIdentifier(Guid identifier) => identifier.ToString("B").ToUpperInvariant();
}
