using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;

namespace Diorama;

internal sealed class PluginDrawing
{
    private readonly List<(Layer Layer, PluginMethod Method)> _methods = new();

    public PluginDrawing(PluginHost host, PluginInfo plugin)
    {
        foreach ((DrawAttribute attribute, MethodInfo info) in PluginMembers.FindMethods<DrawAttribute>(plugin))
        {
            var method = new PluginMethod(host, plugin, info);

            if (FindProblem(attribute, method) is string problem)
                plugin.Report(method.CreateError($"Draw(Layer.{attribute.Layer})", problem));
            else
                _methods.Add((attribute.Layer, method));
        }
    }

    public void Draw(Layer layer, SpriteBatch spriteBatch, DioramaEngine engine, CanvasTexts texts)
    {
        foreach (PluginMethod method in _methods.Where(drawing => drawing.Layer == layer).Select(drawing => drawing.Method))
        {
            if (method.Parameters[0].ParameterType == typeof(SpriteBatch))
            {
                method.Invoke(spriteBatch);
                continue;
            }

            var canvas = new Canvas(engine, spriteBatch, texts);
            method.Invoke(canvas);
            canvas.Finish();
        }
    }

    public bool Has(Layer layer) => _methods.Exists(drawing => drawing.Layer == layer);

    private static string FindProblem(DrawAttribute attribute, PluginMethod method)
    {
        if (method.FindActionProblem() is string problem)
            return problem;

        if (!Enum.IsDefined(attribute.Layer))
            return "there is no such layer";

        return method.Parameters.Length == 1 && (method.Parameters[0].ParameterType == typeof(Canvas) || method.Parameters[0].ParameterType == typeof(SpriteBatch))
            ? null
            : "the method has to take a Canvas or a SpriteBatch";
    }
}
