using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Diorama.ReleaseBuilder;

internal sealed class PluginPlaces
{
    private readonly CSharpCompilation _compilation;

    public PluginPlaces(CSharpCompilation compilation)
    {
        _compilation = compilation;
    }

    public ScriptPlace Find(MemberInfo member)
    {
        if (FindSymbol(member)?.Locations.FirstOrDefault(location => location.IsInSource) is not Location location)
            return null;

        FileLinePositionSpan position = location.GetLineSpan();
        return new ScriptPlace(position.Path, position.StartLinePosition.Line + 1);
    }

    public bool IsAsync(MethodInfo method) => FindSymbol(method) is IMethodSymbol { IsAsync: true };

    public string FindId(Type plugin)
    {
        for (Type type = plugin; type != typeof(Plugin); type = type.BaseType)
        {
            if (FindType(type)?.GetMembers(nameof(Plugin.Id)).FirstOrDefault() is IPropertySymbol property)
                return property.DeclaringSyntaxReferences.Select(reference => FindText(reference.GetSyntax())).FirstOrDefault(text => text is not null);
        }

        return null;
    }

    public IReadOnlyDictionary<string, string> FindStartingValues(Type plugin)
    {
        var values = new Dictionary<string, string>();

        for (Type type = plugin; type != typeof(Plugin); type = type.BaseType)
        {
            foreach (IFieldSymbol field in FindType(type)?.GetMembers().OfType<IFieldSymbol>() ?? Enumerable.Empty<IFieldSymbol>())
            {
                if (field.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax declarator && FindStartingValue(field, declarator) is string value)
                    values.TryAdd(field.Name, value);
            }
        }

        return values;
    }

    private string FindStartingValue(IFieldSymbol field, VariableDeclaratorSyntax declarator)
    {
        if (field.Type.TypeKind == TypeKind.Enum)
        {
            object number = declarator.Initializer is null ? 0 : GetConstant(declarator.Initializer.Value);
            string name = field.Type.GetMembers().OfType<IFieldSymbol>()
                .FirstOrDefault(member => member.HasConstantValue && number is not null && Convert.ToDecimal(member.ConstantValue) == Convert.ToDecimal(number))?.Name;
            return name is null ? null : ScriptValue.ToScriptName(name);
        }

        object value = declarator.Initializer is null
            ? field.Type.SpecialType switch
            {
                SpecialType.System_Boolean => false,
                SpecialType.System_Int32 or SpecialType.System_Single or SpecialType.System_Double => 0,
                _ => null
            }
            : GetConstant(declarator.Initializer.Value);

        return value switch
        {
            null => null,
            bool isOn => isOn ? "true" : "false",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };
    }

    private string FindText(SyntaxNode property)
    {
        ExpressionSyntax[] values = property.DescendantNodes()
            .Select(node => node switch
            {
                ArrowExpressionClauseSyntax arrow => arrow.Expression,
                ReturnStatementSyntax statement => statement.Expression,
                EqualsValueClauseSyntax initializer => initializer.Value,
                _ => null
            })
            .Where(value => value is not null)
            .ToArray();

        return values.Length == 1 ? GetConstant(values[0]) as string : null;
    }

    private object GetConstant(ExpressionSyntax value)
    {
        return _compilation.GetSemanticModel(value.SyntaxTree).GetConstantValue(value) is { HasValue: true } constant ? constant.Value : null;
    }

    private ISymbol FindSymbol(MemberInfo member)
    {
        return member is Type type ? FindType(type) : FindMembers(member).FirstOrDefault(symbol => HasSameParameters(symbol, member));
    }

    private INamedTypeSymbol FindType(Type type)
    {
        return type is null ? null : _compilation.Assembly.GetTypeByMetadataName((type.IsGenericType ? type.GetGenericTypeDefinition() : type).FullName);
    }

    private IEnumerable<ISymbol> FindMembers(MemberInfo member)
    {
        return FindType(member.DeclaringType)?.GetMembers(member.Name) ?? Enumerable.Empty<ISymbol>();
    }

    private static bool HasSameParameters(ISymbol symbol, MemberInfo member)
    {
        return member is not MethodInfo method || symbol is IMethodSymbol { Parameters: var parameters }
            && parameters.Select(parameter => parameter.Name).SequenceEqual(method.GetParameters().Select(parameter => parameter.Name));
    }
}
