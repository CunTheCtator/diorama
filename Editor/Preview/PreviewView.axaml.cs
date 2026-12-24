using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Diorama.Editor;

public sealed partial class PreviewView : UserControl
{
    private Bitmap _image;
    private string _imagePath;
    private LinePreview _linePreview;
    private NovelFolder _novel;
    private NovelFile _file;
    private int _line;
    private PreviewSample _sample;
    private bool _isLive = true;

    public string ImagePath => _imagePath;

    public event Action TurnOnRequested;

    public bool IsLive
    {
        get => _isLive;
        set
        {
            if (value == _isLive)
                return;

            _isLive = value;

            if (_novel is not null)
                Start();
        }
    }

    public PreviewView()
    {
        InitializeComponent();
        TurnOnButton.Click += (_, _) => TurnOnRequested?.Invoke();
        ShowText(" ", null);
    }

    public void Open(NovelFolder novel)
    {
        _novel = novel;
        _file = null;
        _sample = null;
        Start();
    }

    public void Close()
    {
        CloseImage();
        Picture.Source = null;
        _linePreview?.Dispose();
        _linePreview = null;
    }

    public void ShowLine(NovelFile file, int line)
    {
        _file = file;
        _line = line;
        _sample = null;
        CloseImage();
        _linePreview?.ShowLine(file, line);
        Update();
    }

    public void ShowSample(PreviewSample sample)
    {
        if (sample == _sample)
            return;

        _sample = sample;
        CloseImage();
        _linePreview?.ShowSample(sample);
        Update();
    }

    public void RefreshTexts() => _linePreview?.RefreshTexts();

    public void Show(NovelImage image)
    {
        CloseImage();
        _imagePath = image.Path;

        try
        {
            _image = new Bitmap(image.Path);
            Picture.Source = _image;
            Hint.IsVisible = false;
            ShowText($"{image.Name}, {_image.PixelSize.Width} x {_image.PixelSize.Height}", null);
        }
        catch (Exception)
        {
            Picture.Source = null;
            ShowHint("This image can't be read");
            ShowText(image.Name, null);
        }
    }

    public void HideImage()
    {
        if (_imagePath is null)
            return;

        CloseImage();
        Update();
    }

    public void Refresh()
    {
        if (_imagePath is null || File.Exists(_imagePath))
            return;

        CloseImage();
        Update();
    }

    private void Start()
    {
        Close();

        if (_isLive)
        {
            _linePreview = new LinePreview(_novel);
            _linePreview.Changed += Update;

            if (_sample is not null)
                _linePreview.ShowSample(_sample);
            else if (_file is not null)
                _linePreview.ShowLine(_file, _line);
        }

        Update();
    }

    private void CloseImage()
    {
        Picture.Source = _linePreview?.Picture;
        _image?.Dispose();
        _image = null;
        _imagePath = null;
    }

    private void Update()
    {
        if (_imagePath is not null)
            return;

        if (_linePreview is null)
        {
            Picture.Source = null;
            ShowHint("The live preview is off", canTurnOn: true);
            ShowText(" ", null);
            return;
        }

        PreviewReply reply = _linePreview.Reply;
        Picture.Source = _linePreview.Picture;
        Hint.IsVisible = _linePreview.Picture is null;

        if (_linePreview.HasFailed)
            ShowHint("The preview can't be shown on this computer");
        else if (_linePreview.Picture is null)
            ShowHint(reply?.Problem ?? "Starting the preview...");

        ShowText(reply is null ? " " : reply.Problem ?? Describe(reply), reply?.Music);
    }

    private string Describe(PreviewReply reply)
    {
        return _sample is not null ? _sample.Caption : $"Line {reply.Line}, as the player sees it";
    }

    private void ShowHint(string text, bool canTurnOn = false)
    {
        HintText.Text = text;
        TurnOnButton.IsVisible = canTurnOn;
        Hint.IsVisible = true;
    }

    private void ShowText(string caption, string music)
    {
        CaptionText.Text = caption.ReplaceLineEndings(" ");
        ToolTip.SetTip(CaptionText, caption.Length > 1 ? caption : null);
        MusicText.Text = music;
        MusicText.IsVisible = music is not null;
    }
}
