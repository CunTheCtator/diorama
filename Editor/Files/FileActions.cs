using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed class FileActions
{
    private readonly Window _owner;
    private readonly NovelFolder _novel;

    public FileActions(Window owner, NovelFolder novel)
    {
        _owner = owner;
        _novel = novel;
    }

    public Task<NovelFile> CreateScript() => Create("Name of the new script, for example day2:", _novel.CreateScript);

    public async Task<NovelFile> CreatePlugin()
    {
        NovelFile file = null;

        if (await new NewPluginWindow(_novel).ShowDialog<NewPlugin>(_owner) is NewPlugin plugin)
            await Try(() => file = _novel.CreatePlugin(plugin.Name, plugin.Kind));

        return file;
    }

    public async Task OpenInVsCode(NovelFile file, int line)
    {
        if (VsCode.FindProgram() is not string program)
        {
            await Dialogs.Tell(_owner, $"VS Code isn't installed on this computer, or it's in an unusual place. It's free at {VsCode.Website}.");
            return;
        }

        await Try(() =>
        {
            PluginProject.Prepare(_novel.ProjectDirectory);
            Process.Start(VsCode.CreateStart(program, _novel.ProjectDirectory, file.Path, line))?.Dispose();
        });
    }

    public async Task Rename(NovelFile file)
    {
        string oldName = Path.GetFileNameWithoutExtension(file.Name);
        string name = await Dialogs.AskForName(_owner, $"New name for '{file.Name}':", "Rename", oldName);

        if (name is not null)
            await Try(() => _novel.Rename(file, name));
    }

    public async Task Delete(NovelFile file)
    {
        if (await Dialogs.Confirm(_owner, $"Delete '{file.Name}'? This can't be undone.{DescribeJumpsInto(file)}", "Delete"))
            await Try(() => _novel.Delete(file));
    }

    private async Task<NovelFile> Create(string question, Func<string, NovelFile> create)
    {
        string name = await Dialogs.AskForName(_owner, question);
        NovelFile file = null;

        if (name is not null)
            await Try(() => file = create(name));

        return file;
    }

    private async Task Try(Action change)
    {
        try
        {
            change();
        }
        catch (Exception exception) when (exception is GameFileException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            await Dialogs.Tell(_owner, exception.Message);
        }
    }

    private string DescribeJumpsInto(NovelFile file)
    {
        HashSet<string> labels = ScriptView.FindLabels(file).Select(label => label.Name).ToHashSet();
        string[] jumpingFiles = _novel.Files
            .Where(other => other != file && other.IsScript && ScriptPatterns.Jump.Matches(other.Text).Any(match => labels.Contains(match.Groups[1].Value)))
            .Select(other => $"'{other.Name}'")
            .ToArray();

        return file.IsScript && jumpingFiles.Length > 0
            ? $"\n\nIts labels are still used in {string.Join(", ", jumpingFiles)}."
            : "";
    }
}
