using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using DavinciHub.Core.Infrastructure;

namespace DavinciHub.App.Services;

public sealed class WindowDialogService(Func<TopLevel?> topLevel) : IDialogService
{
    public async Task<string?> PickZipAsync()
    {
        if (topLevel() is not { } window) return null;
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("Выберите ZIP с прошивкой", "Select the firmware ZIP"),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("ZIP") { Patterns = ["*.zip", "*.ZIP"], MimeTypes = ["application/zip"] }]
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickDirectoryAsync(string title)
    {
        if (topLevel() is not { } window) return null;
        var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public async Task<string?> SaveTextAsync(string suggestedName, string text)
    {
        if (topLevel() is not { } window) return null;
        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Loc.T("Сохранить журнал", "Save the log"),
            SuggestedFileName = suggestedName,
            DefaultExtension = "txt",
            FileTypeChoices = [new FilePickerFileType("TXT") { Patterns = ["*.txt"], MimeTypes = ["text/plain"] }]
        });
        if (file is null) return null;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(text);
        return file.TryGetLocalPath() ?? file.Name;
    }

    public async Task CopyAsync(string text)
    {
        if (topLevel()?.Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
    }

    public async Task OpenFileAsync(string path)
    {
        if (topLevel() is { } window) await window.Launcher.LaunchFileInfoAsync(new FileInfo(path));
    }

    public async Task OpenDirectoryAsync(string path)
    {
        if (topLevel() is { } window) await window.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
    }

    public async Task OpenUrlAsync(Uri url)
    {
        if (topLevel() is { } window) await window.Launcher.LaunchUriAsync(url);
    }
}
