using Avalonia.Controls;
using Avalonia.Platform.Storage;
using OpenTaan.DataSubEditor.Editor.Views;

namespace OpenTaan.DataSubEditor.Editor.Services;

public enum UnsavedChoice
{
    Save,
    Discard,
    Cancel,
}

/// <summary>Everything the view models need from the windowing system. Keeps them free of Avalonia types.</summary>
public interface IDialogService
{
    Task<string?> PickFolderAsync(string? startFolder);

    Task<string?> PickFileToOpenAsync(string title, string extension, string typeName, string? startFolder);

    Task<string?> PickFileToSaveAsync(string title, string suggestedName, string extension, string typeName, string? startFolder);

    /// <summary>Asks what to do with the changes of the tables named.</summary>
    Task<UnsavedChoice> AskUnsavedChangesAsync(IReadOnlyList<string> tables);

    Task ShowErrorAsync(string title, string message);
}

public sealed class DialogService(Window owner) : IDialogService
{
    public async Task<string?> PickFolderAsync(string? startFolder)
    {
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Open the client's DataSub folder",
            AllowMultiple = false,
            SuggestedStartLocation = await FolderAsync(startFolder),
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickFileToOpenAsync(string title, string extension, string typeName, string? startFolder)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(typeName) { Patterns = [$"*.{extension}"] }, FilePickerFileTypes.All],
            SuggestedStartLocation = await FolderAsync(startFolder),
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickFileToSaveAsync(string title, string suggestedName, string extension, string typeName, string? startFolder)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(typeName) { Patterns = [$"*.{extension}"] }],
            SuggestedStartLocation = await FolderAsync(startFolder),
        });

        return file?.TryGetLocalPath();
    }

    public async Task<UnsavedChoice> AskUnsavedChangesAsync(IReadOnlyList<string> tables)
    {
        var index = await MessageDialog.ShowAsync(
            owner,
            "Unsaved changes",
            $"Save the changes to {string.Join(", ", tables)} before continuing? Each file is encrypted again with its own key.",
            [tables.Count == 1 ? "Save" : "Save all", "Don't save", "Cancel"],
            primaryIndex: 0,
            cancelIndex: 2);

        return index switch
        {
            0 => UnsavedChoice.Save,
            1 => UnsavedChoice.Discard,
            _ => UnsavedChoice.Cancel,
        };
    }

    public Task ShowErrorAsync(string title, string message) =>
        MessageDialog.ShowAsync(owner, title, message, ["OK"], primaryIndex: 0, cancelIndex: 0, isError: true);

    private async Task<IStorageFolder?> FolderAsync(string? path) =>
        string.IsNullOrEmpty(path) || !Directory.Exists(path) ? null : await owner.StorageProvider.TryGetFolderFromPathAsync(path);
}
