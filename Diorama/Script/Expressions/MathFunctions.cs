using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Diorama;

public static class MathFunctions
{
    private static readonly Dictionary<(string Name, int ArgumentCount), MethodInfo> Methods = FindMethods();

    public static bool Exists(string name) => Methods.Keys.Any(key => key.Name == name);

    public static bool Exists(string name, int argumentCount) => Methods.ContainsKey((name, argumentCount));

    public static double Call(string name, double[] numbers)
    {
        MethodInfo method = Methods[(name, numbers.Length)];
        ParameterInfo[] parameters = method.GetParameters();
        var arguments = new object[numbers.Length];

        for (int index = 0; index < numbers.Length; index++)
        {
            arguments[index] = parameters[index].ParameterType == typeof(int)
                ? ToWholeNumber(name, numbers[index])
                : numbers[index];
        }

        try
        {
            return Convert.ToDouble(method.Invoke(null, arguments));
        }
        catch (TargetInvocationException)
        {
            throw new CommandException($"'{name}' can't be used with {string.Join(", ", numbers.Select(number => ScriptValue.ToText(number)))}.");
        }
    }

    private static object ToWholeNumber(string name, double number)
    {
        return number == Math.Truncate(number) && Math.Abs(number) <= int.MaxValue
            ? (int)number
            : throw new CommandException($"'{name}' needs a whole number instead of {ScriptValue.ToText(number)}.");
    }

    private static Dictionary<(string, int), MethodInfo> FindMethods()
    {
        return typeof(Math)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(IsNumberFunction)
            .ToDictionary(method => (ToScriptName(method.Name), method.GetParameters().Length));
    }

    private static bool IsNumberFunction(MethodInfo method)
    {
        Type[] types = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();

        return types.Contains(typeof(double)) &&
               types.All(type => type == typeof(double) || type == typeof(int)) &&
               (method.ReturnType == typeof(double) || method.ReturnType == typeof(int));
    }

    private static string ToScriptName(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
