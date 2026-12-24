using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Diorama.Editor;

public static class ImageImport
{
    private static readonly FilePickerFileType ImageFiles = new("Images")
    {
        Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp" },
        MimeTypes = new[] { "image/png", "image/jpeg", "image/webp" },
        AppleUniformTypeIdentifiers = new[] { "public.png", "public.jpeg", "org.webmproject.webp" }
    };

    public static async Task<IReadOnlyList<(string FileName, byte[] Content)>> Choose(Window owner)
    {
        IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose images",
            AllowMultiple = true,
            FileTypeFilter = new[] { ImageFiles }
        });

        return await FileReader.ReadAll(files);
    }

    public static async Task Add(
        Window owner,
        NovelFolder novel,
        IReadOnlyList<(string FileName, byte[] Content)> files,
        Action onAdded,
        string character = null,
        CharacterLayer layer = CharacterLayer.Whole,
        ImageKind? kind = null)
    {
        var library = new ImageLibrary(novel.GameDirectory);

        for (int index = 0; index < files.Count; index++)
        {
            (string fileName, byte[] content) = files[index];
            string progress = files.Count > 1 ? $"Image {index + 1} of {files.Count}" : "Add image";
            UploadWindow window;

            try
            {
                window = new UploadWindow(novel, library, fileName, content, progress);
            }
            catch (Exception)
            {
                await Dialogs.Tell(owner, $"'{fileName}' can't be read as an image.");
                continue;
            }

            if (kind is ImageKind selectedKind)
                window.SelectKind(selectedKind);

            if (character is not null)
                window.SelectCharacter(character, layer);

            await window.ShowDialog(owner);
            onAdded();
        }
    }
}
