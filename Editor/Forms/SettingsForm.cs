using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Diorama.Editor;

public abstract class SettingsForm : UserControl
{
    private const double WheelStep = 50;

    protected NovelFolder Novel { get; private set; }
    protected NovelFile File { get; private set; }
    protected SettingsEditor Settings { get; private set; }
    protected bool IsRefreshing { get; private set; }
    protected Window Owner => (Window)TopLevel.GetTopLevel(this);

    public Func<Task<bool>> SaveAll { get; init; }
    public abstract string Title { get; }
    public PreviewSample Sample { get; private set; }
    public NovelImage Image { get; private set; }

    public event Action SampleChanged;
    public event Action FilesChanged;

    protected SettingsForm()
    {
        Focusable = true;
        IsTabStop = false;
        FocusAdorner = null;
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
    }

    public void Open(NovelFolder novel, NovelFile file)
    {
        Close();
        Novel = novel;
        File = file;
        Settings = new SettingsEditor(file);
        file.Document.TextChanged += OnTextChanged;
        Refresh();
    }

    public void Close()
    {
        if (File is not null)
            File.Document.TextChanged -= OnTextChanged;

        File = null;
    }

    public bool CanShow(NovelFile file)
    {
        try
        {
            Check(new SettingsEditor(file).Parse());
            return true;
        }
        catch (GameFileException)
        {
            return false;
        }
    }

    public void Reload()
    {
        ForgetFiles();
        Refresh();
    }

    public void Refresh()
    {
        if (File is null || !CanShow(File))
            return;

        IsRefreshing = true;
        ShowSettings(Settings.Parse());
        IsRefreshing = false;
    }

    public virtual void StopSound()
    {
    }

    protected virtual void ForgetFiles()
    {
    }

    protected abstract void Check(SettingsFile settings);

    protected abstract void ShowSettings(SettingsFile settings);

    protected void ShowSample(PreviewSample sample)
    {
        if (sample == Sample)
            return;

        Sample = sample;
        SampleChanged?.Invoke();
    }

    protected void ShowImage(NovelImage image)
    {
        if (image == Image)
            return;

        Image = image;
        SampleChanged?.Invoke();
    }

    protected async Task Rename(string oldName, Func<NameChange> createChange, Action<string> choose)
    {
        try
        {
            if (await new RenameWindow(createChange()).ShowDialog<string>(Owner) is not string name || !await SaveAll())
                return;

            NameChange change = createChange();
            choose(name);
            change.Apply(name);
            await SaveAll();
            ReportFilesChanged();
        }
        catch (Exception exception) when (exception is GameFileException or IOException or UnauthorizedAccessException)
        {
            choose(oldName);
            Refresh();
            await Dialogs.Tell(Owner, $"'{oldName}' can't be renamed, and nothing was changed.\n\n{exception.Message}");
        }
    }

    protected void ReportFilesChanged() => FilesChanged?.Invoke();

    protected void OnTyped(TextBox box, Action<string> change) => box.TextChanged += (_, _) =>
    {
        string text = box.Text ?? "";
        string allowedText = string.Concat(text.Where(character => character != '"' && !char.IsControl(character)));

        if (text != allowedText)
        {
            int caret = Math.Min(box.CaretIndex, allowedText.Length);
            box.Text = allowedText;
            box.CaretIndex = caret;
            return;
        }

        change(text);
    };

    protected static void Fill(TextBox box, string text)
    {
        if (box.Text != text)
            box.Text = text;
    }

    private void OnTextChanged(object sender, EventArgs e)
    {
        Refresh();

        if (IsEffectivelyVisible && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null)
            Focus();
    }

    private static void OnWheel(object sender, PointerWheelEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ComboBox>(includeSelf: true) is not { IsDropDownOpen: false } box)
            return;

        if (box.FindAncestorOfType<ScrollViewer>() is ScrollViewer viewer)
            viewer.Offset -= e.Delta * WheelStep;

        e.Handled = true;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0 || e.Key is not (Key.Z or Key.Y))
            return;

        if (e.Key == Key.Y || e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            File.Document.UndoStack.Redo();
        else
            File.Document.UndoStack.Undo();

        e.Handled = true;
    }
}
