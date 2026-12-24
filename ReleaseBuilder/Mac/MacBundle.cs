using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace Diorama.ReleaseBuilder;

public sealed record MacBundle(string Name, string Identifier, string Version, string Category)
{
    public const string MinimumSystem = "12.0";
    private const string IconFileName = "Icon.icns";
    private const string ProgramDirectory = "MacOS/";
    private const string ResourceDirectory = "Resources/";
    private const string LibraryExtension = ".dylib";

    public IReadOnlyList<PackedFile> Create(
        IReadOnlyList<PackedFile> programFiles, IconPicture icon, params PackedFile[] resources)
    {
        PackedFile program = programFiles.Single(file => file.IsProgram);
        PackedFile[] libraries = programFiles.Where(file => !file.IsProgram).Select(PrepareLibrary).ToArray();
        PackedFile[] allResources = resources
            .Prepend(new PackedFile(IconFileName, MacIcon.Create(icon)))
            .Select(file => file with { Path = ResourceDirectory + file.Path })
            .ToArray();
        byte[] information = CreateInformation(program.Path);
        byte[] resourceList = CreateResourceList(allResources, libraries);
        byte[] signedProgram = MacProgram.Sign(program.Content, Identifier, information, resourceList);

        return libraries
            .Concat(allResources)
            .Append(new PackedFile("Info.plist", information))
            .Append(new PackedFile("_CodeSignature/CodeResources", resourceList))
            .Append(new PackedFile(ProgramDirectory + program.Path, signedProgram, IsProgram: true))
            .Select(file => file with { Path = $"{Name}.app/Contents/{file.Path}" })
            .ToArray();
    }

    private static PackedFile PrepareLibrary(PackedFile file)
    {
        if (Path.GetExtension(file.Path) != LibraryExtension)
            throw new ReleaseException($"This file didn't go into the Mac program: {file.Path}");

        return new PackedFile(ProgramDirectory + file.Path, MacProgram.TakeArm64(file.Content));
    }

    private byte[] CreateInformation(string programName)
    {
        string name = SecurityElement.Escape(Name);
        string version = SecurityElement.Escape(Version);

        return PropertyList.Create($"""
            <dict>
                <key>CFBundleName</key><string>{name}</string>
                <key>CFBundleDisplayName</key><string>{name}</string>
                <key>CFBundleIdentifier</key><string>{Identifier}</string>
                <key>CFBundleExecutable</key><string>{programName}</string>
                <key>CFBundleIconFile</key><string>{IconFileName}</string>
                <key>CFBundlePackageType</key><string>APPL</string>
                <key>CFBundleShortVersionString</key><string>{version}</string>
                <key>CFBundleVersion</key><string>{version}</string>
                <key>LSMinimumSystemVersion</key><string>{MinimumSystem}</string>
                <key>LSApplicationCategoryType</key><string>{Category}</string>
                <key>NSHighResolutionCapable</key><true/>
                <key>NSDocumentsFolderUsageDescription</key><string>Saves are kept in your Documents folder.</string>
            </dict>
            """);
    }

    private static byte[] CreateResourceList(IReadOnlyList<PackedFile> resources, IReadOnlyList<PackedFile> libraries)
    {
        var text = new StringBuilder("<dict>\n<key>files</key>\n<dict>\n");

        foreach (PackedFile file in resources)
            text.Append($"<key>{SecurityElement.Escape(file.Path)}</key><data>{Convert.ToBase64String(SHA1.HashData(file.Content))}</data>\n");

        text.Append("</dict>\n<key>files2</key>\n<dict>\n");

        foreach (PackedFile library in libraries)
        {
            byte[] hash = MacProgram.GetSignatureHash(library.Content);
            text.Append($"<key>{SecurityElement.Escape(library.Path)}</key><dict><key>cdhash</key><data>{Convert.ToBase64String(hash)}</data>");
            text.Append($"<key>requirement</key><string>cdhash H\"{Convert.ToHexStringLower(hash)}\"</string></dict>\n");
        }

        foreach (PackedFile file in resources)
            text.Append($"<key>{SecurityElement.Escape(file.Path)}</key><dict><key>hash2</key><data>{Convert.ToBase64String(SHA256.HashData(file.Content))}</data></dict>\n");

        text.Append("</dict>\n").Append(SigningRules).Append("\n</dict>");
        return PropertyList.Create(text.ToString());
    }

    private const string SigningRules = """
        <key>rules</key>
        <dict>
            <key>^Resources/</key><true/>
            <key>^version.plist$</key><true/>
        </dict>
        <key>rules2</key>
        <dict>
            <key>.*\.dSYM($|/)</key><dict><key>weight</key><real>11</real></dict>
            <key>^(.*/)?\.DS_Store$</key><dict><key>omit</key><true/><key>weight</key><real>2000</real></dict>
            <key>^(Frameworks|SharedFrameworks|PlugIns|Plug-ins|XPCServices|Helpers|MacOS|Library/(Automator|Spotlight|LoginItems))/</key><dict><key>nested</key><true/><key>weight</key><real>10</real></dict>
            <key>^.*</key><true/>
            <key>^Info\.plist$</key><dict><key>omit</key><true/><key>weight</key><real>20</real></dict>
            <key>^PkgInfo$</key><dict><key>omit</key><true/><key>weight</key><real>20</real></dict>
            <key>^Resources/</key><dict><key>weight</key><real>20</real></dict>
            <key>^[^/]+$</key><dict><key>nested</key><true/><key>weight</key><real>10</real></dict>
            <key>^version\.plist$</key><dict><key>weight</key><real>20</real></dict>
        </dict>
        """;
}
