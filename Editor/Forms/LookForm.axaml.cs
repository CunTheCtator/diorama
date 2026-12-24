using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Diorama.Editor;

public sealed partial class LookForm : SettingsForm
{
    private const string FormCaption = "Updates as you change the form";

    private static readonly IReadOnlyDictionary<string, string> Followers = new Dictionary<string, string>
    {
        ["color"] = "bottomColor",
        ["opacity"] = "bottomOpacity",
        ["border"] = "borderOpacity"
    };

    private readonly LookPage[] _pages = LookPages.Create();

    private IReadOnlyList<string> _images;
    private NovelImage _characterImage;
    private string _chosenField;

    public override string Title => "Look";

    private LookPage Page => _pages[Math.Max(PageList.SelectedIndex, 0)];

    public LookForm()
    {
        InitializeComponent();

        foreach (LookPage page in _pages)
        {
            page.Changed += Change;
            page.FieldChosen += OnFieldChosen;
            page.AddImageRequested += async () => await AddImages();
        }

        PageList.ItemsSource = _pages.Select(page => page.PageName).ToArray();
        PageList.SelectedIndex = 0;
        PageList.SelectionChanged += (_, _) => OnPageChosen();
        MatchButton.Click += (_, _) => MatchButtons();
    }

    protected override void ForgetFiles() => _images = null;

    protected override void Check(SettingsFile settings) => InterfaceLook.From(settings);

    protected override void ShowSettings(SettingsFile settings)
    {
        if (_images is null)
            FindImages();

        if (PageHost.Content != Page)
            PageHost.Content = Page;

        bool isMatching = settings.GetBlock(InterfaceLook.HoveredButtonsBlock).Entries.Count == 0;
        MatchPanel.IsVisible = Page.Block == InterfaceLook.HoveredButtonsBlock;
        MatchButton.IsEnabled = !isMatching;
        MatchText.Text = isMatching
            ? "Follows the look of the buttons until you change something here."
            : "How a button looks while the mouse is over it.";

        Page.Show(LookValues.Read(InterfaceLook.From(settings), Page.Block), _images);
        ShowSample(CreateSample());
    }

    private void FindImages()
    {
        NovelImage[] images = new ImageLibrary(Novel.GameDirectory).GetImages()
            .Where(image => image.Layer is CharacterLayer.Whole or CharacterLayer.Face && Novel.CharacterNames.ContainsKey(image.Character ?? ""))
            .ToArray();

        _images = new ConfigChoices(Novel).InterfaceImages;
        _characterImage = images.FirstOrDefault(image => image.Name == CharacterImages.DefaultExpression) ?? images.FirstOrDefault();
    }

    private PreviewSample CreateSample()
    {
        (PreviewSampleKind kind, string caption) = Page.Block switch
        {
            InterfaceLook.NamePlateBlock when Novel.CharacterNames.Count == 0 => (PreviewSampleKind.Character, "Add a character to see their name plate"),
            InterfaceLook.ButtonsBlock => (PreviewSampleKind.Choices, FormCaption),
            InterfaceLook.HoveredButtonsBlock => (PreviewSampleKind.HoveredChoice, "The mouse is over the first choice"),
            InterfaceLook.NovelPageBlock => (PreviewSampleKind.NovelPage, FormCaption),
            InterfaceLook.MenusBlock => _chosenField switch
            {
                "accentColor" => (PreviewSampleKind.ActiveButton, "Auto is on here"),
                "shadeColor" => (PreviewSampleKind.PauseMenu, "The pause menu"),
                "titleButtons" => (PreviewSampleKind.TitleScreen, "The title screen"),
                _ => (PreviewSampleKind.SettingsScreen, "The settings screen")
            },
            _ => (PreviewSampleKind.Character, FormCaption)
        };

        return new PreviewSample(kind, caption)
        {
            Character = _characterImage?.Character ?? Novel.CharacterNames.Keys.FirstOrDefault(),
            Expression = _characterImage?.Name
        };
    }

    private void OnPageChosen()
    {
        if (PageList.SelectedIndex < 0)
            return;

        _chosenField = null;
        Scroller.ScrollToHome();
        Refresh();
    }

    private void OnFieldChosen(string key)
    {
        if (_chosenField == key || File is null)
            return;

        _chosenField = key;
        ShowSample(CreateSample());
    }

    private void Change(IReadOnlyList<(string Key, string Value)> changes)
    {
        _chosenField = changes[0].Key;
        Settings.Change($"{Page.Block}.{_chosenField}", () =>
        {
            foreach ((string key, string value) in changes)
            {
                string follower = Followers.GetValueOrDefault(key);
                string followerValue = follower is null ? null : Page.Get(follower);
                Write(key, value);

                if (followerValue is not null && changes.All(change => change.Key != follower) && Read(Settings.Parse(), follower) != followerValue)
                    Write(follower, followerValue);
            }
        });
    }

    private void Write(string key, string value)
    {
        if (value is not null)
            Settings.Set(Page.Block, key, value, Read(Settings.ParseWithout(Page.Block, key), key));
        else if (Settings.Parse().GetBlock(Page.Block).Has(key))
            Settings.Remove(Page.Block, key);
    }

    private string Read(SettingsFile settings, string key) => LookValues.Read(InterfaceLook.From(settings), Page.Block).GetValueOrDefault(key);

    private void MatchButtons()
    {
        Settings.Change("match buttons", () =>
        {
            foreach (string key in Settings.Parse().GetBlock(InterfaceLook.HoveredButtonsBlock).Entries.Keys.ToArray())
                Settings.Remove(InterfaceLook.HoveredButtonsBlock, key);
        });
    }

    private async Task AddImages()
    {
        await ImageImport.Add(Owner, Novel, await ImageImport.Choose(Owner), ReportFilesChanged, kind: ImageKind.Interface);
    }
}
