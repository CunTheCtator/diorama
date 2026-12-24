using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Controls;

namespace Diorama.Editor;

public sealed partial class ConfigForm : SettingsForm
{
    private const string TitleScreenBlock = "titleScreen";
    private const string GlobalsBlock = "globals";

    private static readonly Regex Version = new(@"^\d+(\.\d+){0,3}$");

    private GameConfig _config;
    private string _firstTitle;

    public override string Title => "Settings";

    public ConfigForm()
    {
        InitializeComponent();
        OnTyped(TitleBox, text => ChangeText(TitleBox, "title", text, null, text.Trim().Length > 0));
        OnTyped(VersionBox, text => ChangeText(VersionBox, "version", text, GameConfig.DefaultVersion, text == _config.Version || Version.IsMatch(text)));
        ConnectNumber(SizeBox, "fontSize", GameConfig.DefaultFontSize);
        ConnectNumber(SpeedBox, "textSpeed", GameConfig.DefaultTextSpeed);
        ConnectNumber(FadeBox, "fade", GameConfig.DefaultFadeSeconds);
        ConnectNumber(MusicFadeBox, "musicFade", GameConfig.DefaultMusicFadeSeconds);
        ConnectChoice(LabelBox, null, "start");
        ConnectChoice(IconBox, null, "icon");
        ConnectChoice(BackgroundBox, TitleScreenBlock, "background");
        ConnectChoice(LogoBox, TitleScreenBlock, "logo");
        ConnectChoice(MusicBox, TitleScreenBlock, "music");
        ConnectChoice(FontBox, null, "font");
        ConnectChoice(BoldFontBox, null, "boldFont");
        AddImageButton.Click += async (_, _) => await AddImages();
        AddVariableButton.Click += async (_, _) => await AddVariable();
    }

    protected override void Check(SettingsFile settings) => GameConfig.From(settings);

    protected override void ShowSettings(SettingsFile settings)
    {
        _config = GameConfig.From(settings);
        _firstTitle ??= _config.Title;
        var choices = new ConfigChoices(Novel);
        TitleScreenConfig titleScreen = _config.TitleScreen;

        ShowText(TitleBox, _config.Title);
        TitleNote.IsVisible = _config.Title != _firstTitle;
        ShowText(VersionBox, _config.Version);
        SizeBox.Show(_config.FontSize);
        SpeedBox.Show(_config.TextSpeed);
        FadeBox.Show(_config.FadeSeconds);
        MusicFadeBox.Show(_config.MusicFadeSeconds);
        Choice.Show(LabelBox, choices.Labels, _config.StartLabel);
        Choice.Show(IconBox, choices.Pictures, _config.Icon, "Same as the logo");
        Choice.Show(BackgroundBox, choices.Backgrounds, titleScreen.Background, "None");
        Choice.Show(LogoBox, choices.Pictures, titleScreen.Logo, "None");
        Choice.Show(MusicBox, choices.Music, titleScreen.Music, "None");
        Choice.Show(FontBox, choices.Fonts, _config.Font, "Built in");
        Choice.Show(BoldFontBox, choices.Fonts, _config.BoldFont, _config.Font is null ? "Built in" : "Same as the font");
        LogoNote.IsVisible = choices.Pictures.Count == 0;
        FontNote.IsVisible = choices.Fonts.Count == 0;
        ShowVariables();
        ShowSample(new PreviewSample(PreviewSampleKind.TitleScreen, "The title screen"));
    }

    private void ShowVariables()
    {
        VariableRow[] rows = VariableRows.Children.OfType<VariableRow>().ToArray();

        if (!rows.Select(row => row.VariableName).SequenceEqual(_config.Globals.Keys))
        {
            rows = _config.Globals.Keys.Select(CreateRow).ToArray();
            VariableRows.Children.Clear();
            VariableRows.Children.AddRange(rows);
        }

        foreach (VariableRow row in rows)
            row.Show(_config.Globals[row.VariableName]);

        NoVariablesText.IsVisible = rows.Length == 0;
    }

    private VariableRow CreateRow(string name)
    {
        var row = new VariableRow(name);
        OnTyped(row.ValueBox, row.ChangeValue);
        row.ValueBox.LostFocus += (_, _) => Refresh();
        row.Changed += (value, isQuoted) => Settings.Set(GlobalsBlock, name, value, isQuoted: isQuoted);
        row.RemoveRequested += () => Settings.Remove(GlobalsBlock, name);
        return row;
    }

    private void ConnectNumber(NumberBox box, string key, float defaultValue)
    {
        box.ValueChanged += number => Settings.Set(null, key, NumberText.Format(number), NumberText.Format(defaultValue));
    }

    private void ConnectChoice(ComboBox box, string block, string key) => box.SelectionChanged += (_, _) =>
    {
        if (!IsRefreshing && box.SelectedItem is Choice choice)
            Settings.Set(block, key, choice.Value);
    };

    private void ChangeText(TextBox box, string key, string text, string defaultValue, bool isAllowed)
    {
        box.Classes.Set("wrong", !isAllowed);

        if (isAllowed && text != (key == "title" ? _config.Title : _config.Version))
            Settings.Set(null, key, text, defaultValue);
    }

    private async Task AddImages()
    {
        await ImageImport.Add(Owner, Novel, await ImageImport.Choose(Owner), ReportFilesChanged);
    }

    private async Task AddVariable()
    {
        string name = await Dialogs.AskForName(
            Owner,
            "Name of the variable, for example playthroughs. Scripts use it as $playthroughs, and its value stays when a new game starts:",
            "Add",
            findProblem: FindVariableProblem);

        if (name is null)
            return;

        Settings.Set(GlobalsBlock, name, "0");
        TextBox valueBox = VariableRows.Children.OfType<VariableRow>().First(row => row.VariableName == name).ValueBox;
        valueBox.Focus();
        valueBox.SelectAll();
    }

    private string FindVariableProblem(string name)
    {
        if (!SettingsBlock.IsVariableName(name))
            return "A variable's name starts with a letter or _, and can't be true or false.";

        return _config.Globals.ContainsKey(name) ? $"'{name}' is already in the list." : null;
    }

    private static void ShowText(TextBox box, string text)
    {
        Fill(box, text);
        box.Classes.Set("wrong", false);
    }
}
