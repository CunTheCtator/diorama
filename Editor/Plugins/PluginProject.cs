using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Diorama.Editor;

public static class PluginProject
{
    public const string FileName = "Plugins.csproj";
    public const string SupportDirectory = ".diorama";

    private const string ResourcePrefix = "Engine/";
    private const string Project = """
        <Project>
          <PropertyGroup>
            <BaseIntermediateOutputPath>.diorama/obj/</BaseIntermediateOutputPath>
            <BaseOutputPath>.diorama/bin/</BaseOutputPath>
          </PropertyGroup>
          <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
          <PropertyGroup>
            <TargetFramework>net9.0</TargetFramework>
            <EnableDefaultItems>false</EnableDefaultItems>
            <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
          </PropertyGroup>
          <ItemGroup>
            <Compile Include="game/plugins/*.cs" />
            <Reference Include=".diorama/*.dll" />
            <Reference Include="game/plugins/*.dll" />
          </ItemGroup>
          <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
        </Project>

        """;

    public static void Prepare(string novelDirectory)
    {
        string path = Path.Combine(novelDirectory, FileName);

        if (Directory.GetFiles(novelDirectory, "*.csproj").Any(project => Path.GetFileName(project) != FileName))
            return;

        string supportDirectory = Path.Combine(novelDirectory, SupportDirectory);
        Directory.CreateDirectory(supportDirectory);
        WriteChanged(Path.Combine(supportDirectory, ".gitignore"), "*\n"u8.ToArray());

        Assembly editor = typeof(PluginProject).Assembly;

        foreach (string name in editor.GetManifestResourceNames().Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
            WriteChanged(Path.Combine(supportDirectory, name[ResourcePrefix.Length..]), Read(editor, name));

        if (!File.Exists(path))
            File.WriteAllText(path, Project.ReplaceLineEndings("\n"));
    }

    private static byte[] Read(Assembly assembly, string name)
    {
        using Stream stream = assembly.GetManifestResourceStream(name);
        using var content = new MemoryStream();
        stream.CopyTo(content);
        return content.ToArray();
    }

    private static void WriteChanged(string path, byte[] content)
    {
        if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
            File.WriteAllBytes(path, content);
    }
}
