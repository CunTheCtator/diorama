using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.Search;
using Diorama.ReleaseBuilder;

namespace Diorama.Editor;

public sealed partial class ScriptView : UserControl
{
    private const double LineHeight = 1.3;

    private static readonly TimeSpan CheckDelay = TimeSpan.FromSeconds(0.4);
    private static readonly Regex DialogueLine = new(@"^\s*[^\s""@$#{}]+\s+"".*""\s*(#voice\s+\S+\s*)?$");
    private static readonly Regex Voice = new(@"\s*#voice\s+\S+\s*$");
    private static readonly Color ProblemFill = Color.FromArgb(48, 255, 138, 112);
    private static readonly Color CurrentLineFill = Color.FromRgb(48, 48, 48);
    private static readonly Color SelectionFill = Color.FromRgb(107, 90, 42);

    private readonly IHighlightingDefinition _scriptColors = LoadHighlighting("Dio.xshd");
    private readonly IHighlightingDefinition _pluginColors = LoadHighlighting("CSharp.xshd");
    private readonly LineMarker _problemMarker = new(ProblemFill);
    private readonly LineMarker _currentLineMarker = new(CurrentLineFill);
    private readonly LineNumbers _lineNumbers;
    private readonly Dictionary<NovelFile, (int Caret, double Scroll)> _positions = new();
    private readonly DispatcherTimer _checkTimer;
    private readonly Cursor _jumpCursor = new(StandardCursorType.Hand);

    private NovelFolder _novel;
    private Suggestions _suggestions;
    private CompletionWindow _suggestionWindow;
    private NovelFile _lastScript;
    private int _checkNumber;
    private SettingsForm _form;
    private bool _prefersText;
    private object[] _readPlugins;

    public event Action FileShown;
    public event Action TextChanged;
    public event Action CaretMoved;
    public event Action Checked;
    public event Action FormChanged;
    public event Action FilesChanged;
    public event Action VsCodeRequested;

    public Func<Task<bool>> SaveAll { get; set; }
    public SettingsForm ShownForm => FormHost.Content as SettingsForm;

    public NovelFile CurrentFile { get; private set; }
    public IReadOnlyList<LabelItem> Labels { get; private set; } = Array.Empty<LabelItem>();
    public LabelItem CurrentLabel { get; private set; }
    public string SelectedText => CodeEditor.IsVisible && !CodeEditor.SelectedText.Contains('\n') ? CodeEditor.SelectedText : "";
    public NovelCheck LatestCheck { get; private set; } = NovelCheck.Empty;
    public int CurrentLine => CodeEditor.TextArea.Caret.Line;

    public ScriptView()
    {
        InitializeComponent();

        CodeEditor.Options.ConvertTabsToSpaces = true;
        CodeEditor.Options.EnableHyperlinks = false;
        CodeEditor.Options.EnableEmailHyperlinks = false;
        CodeEditor.TextArea.IndentationStrategy = new BlockIndentation();
        CodeEditor.Options.LineHeightFactor = LineHeight;
        CodeEditor.TextArea.TextView.BackgroundRenderers.Add(_currentLineMarker);
        CodeEditor.TextArea.TextView.BackgroundRenderers.Add(_problemMarker);
        _lineNumbers = new LineNumbers((IBrush)Application.Current.FindResource("AccentBrush"), CurrentLineFill);
        CodeEditor.TextArea.LeftMargins.Add(_lineNumbers);
        CodeEditor.TextArea.SelectionBrush = new SolidColorBrush(SelectionFill);
        CodeEditor.TextArea.SelectionForeground = null;
        CodeEditor.TextArea.TextEntered += OnTextEntered;
        CodeEditor.KeyDown += OnEditorKeyDown;
        CodeEditor.TextChanged += (_, _) => OnTextChanged();
        CodeEditor.TextArea.Caret.PositionChanged += (_, _) => OnCaretMoved();
        CodeEditor.TextArea.TextView.AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        CodeEditor.TextArea.TextView.PointerMoved += OnPointerMoved;
        SearchPanel.Install(CodeEditor);

        VsCodeButton.Click += (_, _) => VsCodeRequested?.Invoke();
        FormButton.Click += (_, _) => ChooseMode(isForm: true);
        TextButton.Click += (_, _) => ChooseMode(isForm: false);
        ProblemList.SelectionChanged += (_, _) => OnProblemSelected();
        ProblemLine.Click += (_, _) => ShowProblemList(!ProblemPanel.IsVisible);

        _checkTimer = new DispatcherTimer { Interval = CheckDelay };
        _checkTimer.Tick += (_, _) =>
        {
            _checkTimer.Stop();
            CheckNow();
        };
    }

    public void Open(NovelFolder novel)
    {
        _novel = novel;
        _suggestions = new Suggestions(novel);
        _lastScript = null;
        _positions.Clear();
        CloseForm();
        CurrentFile = null;
        CurrentLabel = null;
        Labels = Array.Empty<LabelItem>();
        _readPlugins = null;
        LatestCheck = NovelCheck.Empty;
        Show(novel.Files.FirstOrDefault());
        CheckNow();
    }

    public void Show(NovelFile file)
    {
        if (file is null)
            return;

        if (CurrentFile is not null)
            _positions[CurrentFile] = (CodeEditor.CaretOffset, CodeEditor.VerticalOffset);

        CurrentFile = file;

        if (file.IsScript)
            _lastScript = file;

        CodeEditor.SyntaxHighlighting = file.IsPlugin ? _pluginColors : _scriptColors;
        CodeEditor.Document = file.Document;
        (int caret, double scroll) = _positions.GetValueOrDefault(file);
        CodeEditor.CaretOffset = Math.Min(caret, file.Document.TextLength);
        CodeEditor.UpdateLayout();
        ((IScrollable)CodeEditor.TextArea.TextView).Offset = new Vector(0, scroll);
        RefreshLabels();
        OpenForm();
        OnCaretMoved();
        MarkProblems();
        FileShown?.Invoke();
    }

    public void ShowCurrentVersion()
    {
        NovelFile current = _novel.FindCurrent(CurrentFile);

        if (current is null)
            Show(_novel.Files.FirstOrDefault());
        else if (current != CurrentFile)
            Show(current);
    }

    public void GoTo(int lineNumber)
    {
        ShowMode(isForm: false);
        int line = Math.Clamp(lineNumber, 1, CodeEditor.Document.LineCount);
        CodeEditor.CaretOffset = CodeEditor.Document.GetLineByNumber(line).Offset;
        CodeEditor.ScrollToLine(line);
        Dispatcher.UIThread.Post(FocusText);
    }

    public void Select(SearchResult result, bool takesFocus)
    {
        if (_novel.Files.FirstOrDefault(file => file.Name == result.FileName) is not NovelFile file)
            return;

        if (file != CurrentFile)
            Show(file);

        ShowMode(isForm: false);
        CodeEditor.Select(result.Offset, result.Length);
        CodeEditor.ScrollToLine(result.Line);

        if (takesFocus)
            Dispatcher.UIThread.Post(FocusText);
    }

    public void FocusText() => CodeEditor.TextArea.Focus();

    public static IReadOnlyList<LabelItem> FindLabels(NovelFile file) => ScriptPatterns.Label.Matches(file.Text)
        .Select(match => new LabelItem(match.Groups[1].Value, file.Document.GetLineByOffset(match.Groups[1].Index).LineNumber))
        .ToArray();

    public async void CheckNow()
    {
        NovelFolder novel = _novel;
        IReadOnlyList<PluginSource> plugins = novel.PluginSources;
        IReadOnlyList<string> libraries = novel.PluginLibraries;
        object[] state = plugins.Concat(libraries.Select(path => (object)(path, File.GetLastWriteTimeUtc(path)))).ToArray();
        ShowCheck();
        int checkNumber = _checkNumber;

        if (_readPlugins?.SequenceEqual(state) == true)
            return;

        _readPlugins = state;
        PluginCode code = await Task.Run(() => PluginReader.Read(plugins, libraries));

        if (_readPlugins != state || novel != _novel)
            return;

        novel.Use(code);

        if (checkNumber == _checkNumber)
            ShowCheck();
        else
            UpdateCheck();
    }

    private void ShowCheck()
    {
        UpdateCheck();
        ShowProblems(LatestCheck.Problems, "No problems found so far");
    }

    private void UpdateCheck()
    {
        LatestCheck = ProblemFinder.Find(_novel);
        _novel.PluginCatalog = LatestCheck.Plugins;
        RefreshLabels();
        UpdateContentForm();
        Checked?.Invoke();
    }

    public void ShowProblems(IReadOnlyList<Problem> problems, string successText)
    {
        _checkNumber++;
        string[] fileNames = _novel.Files.Select(file => file.Name).ToArray();
        HashSet<string> placedMessages = problems.Where(problem => problem.FileName is not null).Select(problem => problem.Message).ToHashSet();
        problems = problems
            .Distinct()
            .Where(problem => problem.FileName is not null || !placedMessages.Contains(problem.Message))
            .OrderBy(problem => Array.IndexOf(fileNames, problem.FileName))
            .ThenBy(problem => problem.Line)
            .ToArray();
        ProblemHeading.Text = problems.Count switch
        {
            0 => successText,
            1 => "1 problem",
            _ => $"{problems.Count} problems"
        };
        FirstProblem.Text = problems.Count > 0 ? problems[0].ToString().ReplaceLineEndings(" ") : "";
        ProblemDot.IsVisible = problems.Count > 0;
        ProblemArrow.IsVisible = problems.Count > 0;
        ProblemLine.IsEnabled = problems.Count > 0;
        ProblemList.ItemsSource = problems;

        if (problems.Count == 0)
            ShowProblemList(false);

        MarkProblems();
    }

    public void ShowProblemList(bool isShown)
    {
        ProblemPanel.IsVisible = isShown;
        ProblemArrow.RenderTransform = isShown ? new RotateTransform(180) : null;
    }

    public void InsertLine(string text)
    {
        if (CurrentFile is not { IsScript: true })
            Show(_novel.Files.FirstOrDefault(file => file == _lastScript) ?? _novel.Files.FirstOrDefault(file => file.IsScript));

        TextDocument document = CodeEditor.Document;
        DocumentLine line = document.GetLineByOffset(CodeEditor.CaretOffset);
        string lineText = document.GetText(line);

        if (text.StartsWith("#voice"))
        {
            InsertVoice(line, lineText, text);
            return;
        }

        string indentation = lineText[..^lineText.TrimStart().Length];

        if (lineText.TrimEnd().EndsWith('{'))
            indentation += BlockIndentation.Step;

        string newLine = TextUtilities.GetNewLineFromDocument(document, line.LineNumber);
        string insertion = lineText.Trim().Length == 0 ? text : $"{newLine}{indentation}{text}";

        document.Insert(line.EndOffset, insertion);
        CodeEditor.CaretOffset = line.EndOffset;
        CodeEditor.Focus();
    }

    private async void InsertVoice(DocumentLine line, string lineText, string text)
    {
        if (!DialogueLine.IsMatch(lineText))
        {
            await Dialogs.Tell((Window)TopLevel.GetTopLevel(this), "Put the cursor on the line this voice belongs to first, for example: taavi \"Welcome.\"");
            return;
        }

        CodeEditor.Document.Replace(line, $"{Voice.Replace(lineText, "").TrimEnd()} {text}");
        CodeEditor.Focus();
    }

    public void RefreshForm() => _form?.Reload();

    private void OpenForm()
    {
        CloseForm();
        _form = CurrentFile.Name switch
        {
            NovelFolder.CharactersFileName => new CharactersForm { SaveAll = SaveAll },
            InterfaceLook.FileName => new LookForm(),
            GalleryConfig.FileName => new GalleryForm { SaveAll = SaveAll },
            NovelFolder.AliasesFileName => new AliasesForm { SaveAll = SaveAll },
            NovelFolder.ConfigFileName => new ConfigForm(),
            string name when FindContent(name) is PluginContentFile content => new ContentForm(content) { SaveAll = SaveAll },
            _ => null
        };
        VsCodeButton.IsVisible = CurrentFile.IsPlugin;
        ModeSwitch.IsVisible = _form is not null;
        FormHeader.IsVisible = _form is not null || CurrentFile.IsPlugin;
        FormTitle.Text = _form?.Title ?? Path.GetFileName(CurrentFile.Name);

        if (_form is not null)
        {
            _form.SampleChanged += () => FormChanged?.Invoke();
            _form.FilesChanged += () => FilesChanged?.Invoke();
            _form.Open(_novel, CurrentFile);
        }

        ShowMode(!_prefersText);
    }

    private PluginContentFile FindContent(string name) => _novel.PluginCatalog.Files.FirstOrDefault(file => file.Path == name);

    private void UpdateContentForm()
    {
        if (CurrentFile is not { IsPluginContent: true })
            return;

        if (FindContent(CurrentFile.Name) is PluginContentFile content && _form is ContentForm form && form.TryUse(content))
            return;

        if (_form is not null || FindContent(CurrentFile.Name) is not null)
            OpenForm();
    }

    private void CloseForm()
    {
        FormHost.Content = null;
        _form?.Close();
        _form = null;
    }

    private void ChooseMode(bool isForm)
    {
        _prefersText = !isForm;
        ShowMode(isForm);

        if (!isForm)
            CodeEditor.TextArea.Focus();
    }

    private void ShowMode(bool isForm)
    {
        bool canShowForm = _form?.CanShow(CurrentFile) == true;
        bool isFormShown = isForm && canShowForm;
        FormHost.Content = isFormShown ? _form : null;
        FormHost.IsVisible = isFormShown;
        CodeEditor.IsVisible = !isFormShown;
        FormButton.IsEnabled = canShowForm;
        FormButton.Classes.Set("chosen", isFormShown);
        TextButton.Classes.Set("chosen", !isFormShown);
        ToolTip.SetTip(FormButton, canShowForm ? null : "The form can be opened once the problem in the text is fixed");
        FormChanged?.Invoke();
    }

    private void OnCaretMoved()
    {
        _currentLineMarker.Lines = new[] { CurrentLine };
        CodeEditor.TextArea.TextView.InvalidateLayer(_currentLineMarker.Layer);
        _lineNumbers.InvalidateVisual();

        if (CurrentFile is { IsScript: true })
            CurrentLabel = Labels.LastOrDefault(label => label.Line <= CurrentLine);

        CaretMoved?.Invoke();
    }

    private void RefreshLabels()
    {
        if (CurrentFile.IsScript)
        {
            Labels = FindLabels(CurrentFile)
                .Select(label => label with { IsUnused = LatestCheck.UnusedLabels.Contains(label.Name) })
                .ToArray();
            CurrentLabel = Labels.LastOrDefault(label => label.Line <= CurrentLine);
        }
    }

    private void OnPointerPressed(object sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(CodeEditor).Properties.IsLeftButtonPressed || FindJumpTarget(e) is not LabelItem target)
            return;

        e.Handled = true;
        Show(_novel.Files.First(file => file.IsScript && FindLabels(file).Contains(target)));
        GoTo(target.Line);
    }

    private void OnPointerMoved(object sender, PointerEventArgs e)
    {
        TextView textView = CodeEditor.TextArea.TextView;

        if (FindJumpTarget(e) is null)
            textView.ClearValue(CursorProperty);
        else
            textView.Cursor = _jumpCursor;
    }

    private LabelItem FindJumpTarget(PointerEventArgs e)
    {
        TextView textView = CodeEditor.TextArea.TextView;

        if (CurrentFile is not { IsScript: true } || (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
            return null;

        if (textView.GetPosition(e.GetPosition(textView) + textView.ScrollOffset) is not TextViewPosition position)
            return null;

        string line = CodeEditor.Document.GetText(CodeEditor.Document.GetLineByNumber(position.Line));
        Match jump = ScriptPatterns.Jump.Matches(line)
            .FirstOrDefault(match => position.Column > match.Index && position.Column <= match.Index + match.Length + 1);

        return jump is null ? null : _novel.Files
            .Where(file => file.IsScript)
            .SelectMany(FindLabels)
            .FirstOrDefault(label => label.Name == jump.Groups[1].Value);
    }

    private void MarkProblems()
    {
        _problemMarker.Lines = (ProblemList.ItemsSource as IEnumerable<Problem> ?? Enumerable.Empty<Problem>())
            .Where(problem => problem.FileName == CurrentFile?.Name)
            .Select(problem => problem.Line)
            .ToHashSet();
        CodeEditor.TextArea.TextView.InvalidateLayer(_problemMarker.Layer);
    }

    private void OnTextChanged()
    {
        if (CurrentFile is null)
            return;

        _checkTimer.Stop();
        _checkTimer.Start();
        RefreshLabels();
        ShowMode(ShownForm is not null);
        OnCaretMoved();
        TextChanged?.Invoke();
    }

    private void OnProblemSelected()
    {
        if (ProblemList.SelectedItem is not Problem { FileName: not null } problem)
            return;

        Show(_novel.Files.FirstOrDefault(file => file.Name == problem.FileName));

        if (problem.Line > 0)
            GoTo(problem.Line);

        ProblemList.SelectedItem = null;
    }

    private void OnEditorKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Control)
        {
            ShowSuggestions();
            e.Handled = true;
        }
    }

    private void OnTextEntered(object sender, TextInputEventArgs e)
    {
        if (e.Text == "}")
            AlignClosingBrace();

        ShowSuggestions();
    }

    private void AlignClosingBrace()
    {
        DocumentLine line = CodeEditor.Document.GetLineByOffset(CodeEditor.CaretOffset);
        string text = CodeEditor.Document.GetText(line);

        if (text.Trim() == "}" && text.StartsWith(BlockIndentation.Step))
            CodeEditor.Document.Remove(line.Offset, BlockIndentation.Step.Length);
    }

    private void ShowSuggestions()
    {
        _suggestionWindow?.Close();

        if (CurrentFile is not { IsScript: true })
            return;

        int caret = CodeEditor.CaretOffset;
        DocumentLine line = CodeEditor.Document.GetLineByOffset(caret);
        string lineStart = CodeEditor.Document.GetText(line.Offset, caret - line.Offset);
        IReadOnlyList<string> names = _suggestions.Find(lineStart);

        if (names.Count == 0)
            return;

        _suggestionWindow = new CompletionWindow(CodeEditor.TextArea)
        {
            StartOffset = caret - Suggestions.GetTypedWord(lineStart).Length
        };

        foreach (string name in names)
            _suggestionWindow.CompletionList.CompletionData.Add(new SuggestionItem(name));

        _suggestionWindow.CompletionList.SelectedItem = _suggestionWindow.CompletionList.CompletionData[0];
        _suggestionWindow.Closed += (_, _) => _suggestionWindow = null;
        _suggestionWindow.Show();
    }

    private static IHighlightingDefinition LoadHighlighting(string name)
    {
        using Stream stream = typeof(ScriptView).Assembly.GetManifestResourceStream(name);
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
