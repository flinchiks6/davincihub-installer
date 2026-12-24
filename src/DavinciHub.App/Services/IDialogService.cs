namespace DavinciHub.App.Services;

/// <summary>Operating system dialogs, separated so that view models can be tested without a window.</summary>
public interface IDialogService
{
    Task<string?> PickZipAsync();
    Task<string?> PickDirectoryAsync(string title);

    /// <summary>Returns the chosen path, or null when the user cancelled.</summary>
    Task<string?> SaveTextAsync(string suggestedName, string text);
    Task CopyAsync(string text);
    Task OpenFileAsync(string path);
    Task OpenDirectoryAsync(string path);
    Task OpenUrlAsync(Uri url);
}
