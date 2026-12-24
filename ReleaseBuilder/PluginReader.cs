using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;

namespace Diorama.ReleaseBuilder;

public static class PluginReader
{
    private const string RegisterName = nameof(CommandRegistry.Register);
    private const string VariablesName = nameof(Plugin.VariableNames);

    public static PluginCode Read(IReadOnlyList<PluginSource> sources, IReadOnlyList<string> libraryPaths)
    {
        try
        {
            byte[][] libraries = libraryPaths.Select(File.ReadAllBytes).ToArray();
            CSharpCompilation compilation = PluginCompiler.CreateCompilation(sources, libraries);
            var places = new PluginPlaces(compilation);

            if (sources.Count + libraries.Length == 0)
                return new PluginCode(Array.Empty<PluginOutline>(), Array.Empty<Type>(), new HashSet<string>(), Array.Empty<string>(), places);

            IReadOnlyList<string> problems = PluginCompiler.DescribeErrors(compilation.GetDiagnostics());
            using var outline = new MemoryStream();
            EmitResult result = compilation.Emit(outline, options: new EmitOptions(metadataOnly: true));

            if (!result.Success)
                return PluginCode.Failed(problems.Count > 0 ? problems.ToArray() : PluginCompiler.DescribeErrors(result.Diagnostics).ToArray());

            Type[] types = LoadTypes(libraries.Append(outline.ToArray())).ToArray();
            PluginOutline[] plugins = types
                .Where(IsPlugin)
                .Select(type => Describe(type, places))
                .ToArray();

            return new PluginCode(plugins, types.Where(IsReplacement).ToArray(), FindFreeFiles(compilation, libraryPaths, libraries), problems, places);
        }
        catch (ReflectionTypeLoadException exception)
        {
            return PluginCode.Failed($"The plugins can't be read: {exception.LoaderExceptions.FirstOrDefault()?.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BadImageFormatException or TypeLoadException)
        {
            return PluginCode.Failed($"The plugins can't be read: {exception.Message}");
        }
    }

    private static IEnumerable<Type> LoadTypes(IEnumerable<byte[]> assemblies)
    {
        var context = new AssemblyLoadContext("Plugin outlines", isCollectible: true);
        return assemblies.Select(content => context.LoadFromStream(new MemoryStream(content))).ToArray().SelectMany(assembly => assembly.GetTypes());
    }

    private static bool IsPlugin(Type type)
    {
        return type.IsSubclassOf(typeof(Plugin)) && !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) is not null;
    }

    private static bool IsReplacement(Type type) => type.GetCustomAttributes<ReplacesAttribute>().Any();

    private static PluginOutline Describe(Type type, PluginPlaces places)
    {
        string id = places.FindId(type) ?? type.GetCustomAttribute<PluginIdAttribute>()?.Id ?? type.Name;
        return new PluginOutline(type, id, places.FindStartingValues(type), places.IsAsync);
    }

    private static HashSet<string> FindFreeFiles(CSharpCompilation compilation, IEnumerable<string> libraryPaths, IEnumerable<byte[]> libraries)
    {
        return compilation.SyntaxTrees
            .Where(tree => tree.GetRoot().DescendantNodes().Any(IsFree))
            .Select(tree => tree.FilePath)
            .Concat(libraryPaths.Zip(libraries).Where(library => IsFree(library.Second)).Select(library => library.First))
            .ToHashSet();
    }

    private static bool IsFree(SyntaxNode node) => node switch
    {
        MemberAccessExpressionSyntax { Name.Identifier.Text: RegisterName } access => access.Expression.ToString().EndsWith("ommands"),
        PropertyDeclarationSyntax { Identifier.Text: VariablesName } => true,
        _ => false
    };

    private static bool IsFree(byte[] library)
    {
        using var file = new PEReader(new MemoryStream(library));

        if (!file.HasMetadata)
            return false;

        MetadataReader reader = file.GetMetadataReader();
        return reader.PropertyDefinitions.Any(handle => reader.GetString(reader.GetPropertyDefinition(handle).Name) == VariablesName)
            || reader.MemberReferences.Select(reader.GetMemberReference).Any(member => IsRegister(reader, member));
    }

    private static bool IsRegister(MetadataReader reader, MemberReference member)
    {
        return reader.GetString(member.Name) == RegisterName
            && member.Parent.Kind == HandleKind.TypeReference
            && reader.GetString(reader.GetTypeReference((TypeReferenceHandle)member.Parent).Name) == nameof(CommandRegistry);
    }
}
