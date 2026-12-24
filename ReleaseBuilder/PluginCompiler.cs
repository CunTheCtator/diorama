using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Text;
using Basic.Reference.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace Diorama.ReleaseBuilder;

public static class PluginCompiler
{
    public const string AssemblyName = "NovelPlugins";

    private static readonly Lazy<IReadOnlyList<MetadataReference>> EngineReferences = new(() =>
        FindEngineAssemblies().Select(CreateReference).ToArray());

    public static PluginBuild Compile(IReadOnlyList<PluginSource> sources, IReadOnlyList<string> libraryPaths)
    {
        if (sources.Count == 0)
            return new PluginBuild(null, Array.Empty<string>());

        using var stream = new MemoryStream();
        EmitResult result = CreateCompilation(sources, libraryPaths.Select(File.ReadAllBytes))
            .Emit(stream, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.Embedded));

        return result.Success
            ? new PluginBuild(stream.ToArray(), Array.Empty<string>())
            : new PluginBuild(null, DescribeErrors(result.Diagnostics));
    }

    internal static CSharpCompilation CreateCompilation(IEnumerable<PluginSource> sources, IEnumerable<byte[]> libraries)
    {
        return CSharpCompilation.Create(
            AssemblyName,
            sources.Select(source => CSharpSyntaxTree.ParseText(source.Text, path: source.FileName, encoding: Encoding.UTF8)),
            Net90.References.All
                .Concat(EngineReferences.Value)
                .Concat(libraries.Select(content => MetadataReference.CreateFromImage(content))),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release)
        );
    }

    internal static IReadOnlyList<string> DescribeErrors(IEnumerable<Diagnostic> diagnostics)
    {
        return diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .OrderBy(diagnostic => diagnostic.Location.SourceTree?.FilePath, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .Select(Describe)
            .ToArray();
    }

    private static string Describe(Diagnostic diagnostic)
    {
        FileLinePositionSpan position = diagnostic.Location.GetLineSpan();

        return diagnostic.Location.IsInSource
            ? $"{position.Path}, line {position.StartLinePosition.Line + 1}: {diagnostic.GetMessage()}"
            : diagnostic.GetMessage();
    }

    private static IReadOnlyCollection<Assembly> FindEngineAssemblies()
    {
        var found = new HashSet<Assembly>();
        var waiting = new Queue<Assembly>(new[] { typeof(DioramaEngine).Assembly });

        while (waiting.TryDequeue(out Assembly assembly))
        {
            if (!found.Add(assembly))
                continue;

            foreach (AssemblyName name in assembly.GetReferencedAssemblies().Where(name => !IsFramework(name.Name)))
                waiting.Enqueue(Assembly.Load(name));
        }

        return found;
    }

    private static bool IsFramework(string name)
    {
        return name is "System" or "netstandard" or "mscorlib" || name.StartsWith("System.") || name.StartsWith("Microsoft.");
    }

    private static unsafe MetadataReference CreateReference(Assembly assembly)
    {
        if (!assembly.TryGetRawMetadata(out byte* content, out int length))
            throw new InvalidOperationException($"'{assembly.GetName().Name}' can't be used for plugins.");

        return AssemblyMetadata.Create(ModuleMetadata.CreateFromMetadata((IntPtr)content, length)).GetReference();
    }
}
