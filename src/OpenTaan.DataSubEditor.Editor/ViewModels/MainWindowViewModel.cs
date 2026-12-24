using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Validation;
using OpenTaan.DataSubEditor.Editor.Services;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>A file of the opened folder in the list on the left.</summary>
public sealed partial class TableEntryViewModel(WorkspaceFile file, DocumentViewModel? document, Action<TableEntryViewModel> open) : ObservableObject
{
    public string Path => file.Path;

    public string FileName => file.FileName;

    public string Title => (document?.Table ?? DataSubTables.ByFileName(file.FileName))?.Title ?? file.FileName;

    public string ToolTip => file.Problem ?? $"{document!.Table.Description}\n{file.Path}";

    public DocumentViewModel? Document => document;

    public string? Problem => file.Problem;

    public bool IsBroken => file.Problem is not null;

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [ObservableProperty]
    public partial bool IsModified { get; set; }

    [RelayCommand]
    private void Open() => open(this);
}

/// <summary>A folder opened before.</summary>
public sealed partial class RecentFolderViewModel(string path, Func<string, Task> open) : ObservableObject
{
    public string Path => path;

    public string Name => System.IO.Path.GetFileName(path);

    public string Parent => System.IO.Path.GetDirectoryName(path) ?? string.Empty;

    [RelayCommand]
    private Task Open() => open(path);
}

/// <summary>The window: the opened folder, its tables, and everything that reads or writes files.</summary>
public sealed partial class MainWindowViewModel : ObservableObject, IWorkspaceHost
{
    private const string Product = "OpenTaan DataSub Editor";

    private readonly IDialogService _dialogs;
    private readonly AppSettings _settings;
    private DataSubWorkspace? _workspace;

    public MainWindowViewModel(IDialogService dialogs, AppSettings settings)
    {
        _dialogs = dialogs;
        _settings = settings;
        ShowRecent();
    }

    public ObservableCollection<TableEntryViewModel> Tables { get; } = [];

    public ObservableCollection<RecentFolderViewModel> RecentFolders { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDocument), nameof(HasNoDocument), nameof(WindowTitle), nameof(FileName), nameof(FilePath), nameof(HasOtherChanges))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(SaveCopyCommand), nameof(ExportXmlCommand), nameof(ImportXmlCommand))]
    public partial DocumentViewModel? Current { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsOpening { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOtherChanges), nameof(SaveAllLabel))]
    public partial int ModifiedCount { get; set; }

    public bool HasDocument => Current is not null;

    public bool HasNoDocument => Current is null;

    public bool HasFolder => _workspace is not null;

    public bool HasNoFolder => _workspace is null;

    public bool HasRecentFolders => RecentFolders.Count > 0;

    public string FolderName => _workspace is null ? string.Empty : Path.GetFileName(_workspace.Folder);

    public string FolderPath => _workspace?.Folder ?? string.Empty;

    public string FileName => Current?.Document.FileName ?? string.Empty;

    public string FilePath => Current?.Document.FilePath ?? string.Empty;

    public string WindowTitle => Current is null ? Product : $"{Current.Table.Title} ({FileName}) — {Product}";

    /// <summary>Whether saving the table that shows would leave changes in others.</summary>
    public bool HasOtherChanges => ModifiedCount > (Current?.HasChanges == true ? 1 : 0);

    public string SaveAllLabel => $"Save all ({ModifiedCount})";

    /// <summary>The search box should take keyboard focus.</summary>
    public event EventHandler? FocusSearchRequested;

    // ---- IWorkspaceHost ---------------------------------------------------------------------

    public ReferenceCatalog CatalogFor(DataSubDocument document) => _workspace?.CatalogFor(document) ?? document.Catalog;

    public void Report(string message) => StatusMessage = message;

    public void GoTo(RefKind kind, uint id)
    {
        foreach (var entry in Tables)
        {
            if (entry.Document is { } document
                && document.Document.Root.DescendantsAndSelf().FirstOrDefault(node => node.Element?.Provides == kind
                    && node.Element.IdentityOf(node) is { } identity
                    && node.Element.FindField(node.Element.IdField!)!.TryParse(identity, out var own) && own == id) is { } found)
            {
                Activate(entry);
                document.Show(found);
                return;
            }
        }

        StatusMessage = "What it names is not in any opened table";
    }

    // ---- Opening ----------------------------------------------------------------------------

    [RelayCommand]
    private async Task OpenFolder()
    {
        if (await _dialogs.PickFolderAsync(_workspace?.Folder ?? _settings.RecentFolders.FirstOrDefault()) is { } folder)
        {
            await OpenPathAsync(folder);
        }
    }

    [RelayCommand]
    private async Task OpenFile()
    {
        if (await _dialogs.PickFileToOpenAsync("Open a DataSub file", "0m", "DataSub table", _workspace?.Folder ?? _settings.RecentFolders.FirstOrDefault()) is { } file)
        {
            await OpenPathAsync(file);
        }
    }

    /// <summary>Opens a folder, or the folder of a file with that file showing.</summary>
    public async Task OpenPathAsync(string path)
    {
        if (IsOpening || !await ConfirmDiscardChangesAsync())
        {
            return;
        }

        var file = File.Exists(path) ? Path.GetFullPath(path) : null;
        IsOpening = true;
        try
        {
            var workspace = await Task.Run(() => DataSubWorkspace.Open(file is null ? path : Path.GetDirectoryName(file)!, file));
            if (file is null && workspace.Files.All(known => known.Document is null))
            {
                await _dialogs.ShowErrorAsync("No DataSub tables here", workspace.Files.Count == 0
                    ? $"{path} has none of the files data00.0m to data09.0m. Pick the DataSub folder of the client."
                    : string.Join("\n\n", workspace.Files.Select(known => $"{known.FileName}: {known.Problem}")));
                return;
            }

            Show(workspace, file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await _dialogs.ShowErrorAsync("Could not open the folder", ex.Message);
        }
        finally
        {
            IsOpening = false;
        }

        if (file is not null && Tables.FirstOrDefault(entry => entry.Path == file) is { Problem: { } problem } broken)
        {
            await _dialogs.ShowErrorAsync($"Could not open {broken.FileName}", problem);
        }
    }

    private void Show(DataSubWorkspace workspace, string? file)
    {
        Current = null;
        Tables.Clear();
        _workspace = workspace;
        foreach (var opened in workspace.Files)
        {
            var document = opened.Document is null ? null : new DocumentViewModel(this, opened.Document);
            var entry = new TableEntryViewModel(opened, document, OpenEntry);
            Tables.Add(entry);
            if (document is not null)
            {
                document.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(DocumentViewModel.ChangeCount))
                    {
                        entry.IsModified = document.HasChanges;
                        CountModified();
                    }
                };
            }
        }

        CountModified();
        _settings.AddRecent(workspace.Folder);
        ShowRecent();
        OnPropertyChanged(nameof(HasFolder));
        OnPropertyChanged(nameof(HasNoFolder));
        OnPropertyChanged(nameof(FolderName));
        OnPropertyChanged(nameof(FolderPath));

        if ((Tables.FirstOrDefault(entry => entry.Path == file && entry.Document is not null) ?? Tables.FirstOrDefault(entry => entry.Document is not null)) is { } first)
        {
            Activate(first);
        }

        var broken = Tables.Count(entry => entry.IsBroken);
        var inexact = Tables.Where(entry => entry.Document?.Document.KeepsRecords == false).Select(entry => entry.FileName).ToList();
        StatusMessage = broken > 0 ? $"Opened {Tables.Count - broken} tables; {broken} could not be opened"
            : inexact.Count > 0 ? $"{string.Join(", ", inexact)} was not written by the client's own tool; saving numbers its objects again"
            : $"Opened {Tables.Count} table{(Tables.Count == 1 ? string.Empty : "s")} · every checksum is right";
    }

    private async void OpenEntry(TableEntryViewModel entry)
    {
        if (entry.Problem is { } problem)
        {
            await _dialogs.ShowErrorAsync($"Could not open {entry.FileName}", problem);
            return;
        }

        Activate(entry);
    }

    private void Activate(TableEntryViewModel entry)
    {
        if (entry.Document is not { } document)
        {
            return;
        }

        foreach (var other in Tables)
        {
            other.IsActive = other == entry;
        }

        if (Current != document)
        {
            // The view stays the one the user was on, and what other tables name may have changed since.
            document.ActiveView = Current?.ActiveView ?? EditorView.Tree;
            document.Refresh();
            if (document.SelectedNode is null)
            {
                document.Select(document.Document.Root.Children[0]);
            }

            Current = document;
        }
    }

    private void CountModified()
    {
        ModifiedCount = Tables.Count(entry => entry.IsModified);
        OnPropertyChanged(nameof(HasOtherChanges));
        SaveAllCommand.NotifyCanExecuteChanged();
    }

    // ---- Saving -----------------------------------------------------------------------------

    /// <summary>Called by the window before closing. Returns false to keep the window open.</summary>
    public Task<bool> ConfirmCloseAsync() => ConfirmDiscardChangesAsync();

    private async Task<bool> ConfirmDiscardChangesAsync()
    {
        var modified = Tables.Where(entry => entry.IsModified).ToList();
        return modified.Count == 0 || await _dialogs.AskUnsavedChangesAsync([.. modified.Select(entry => entry.Title)]) switch
        {
            UnsavedChoice.Save => await SaveAsync([.. modified.Select(entry => entry.Document!)]),
            UnsavedChoice.Discard => true,
            _ => false,
        };
    }

    [RelayCommand(CanExecute = nameof(HasDocument))]
    private Task Save() => SaveAsync([Current!]);

    [RelayCommand(CanExecute = nameof(CanSaveAll))]
    private Task SaveAll() => SaveAsync([.. Tables.Where(entry => entry.IsModified).Select(entry => entry.Document!)]);

    private bool CanSaveAll() => ModifiedCount > 0;

    private async Task<bool> SaveAsync(IReadOnlyList<DocumentViewModel> documents)
    {
        // Everything is checked first, so that tables that name each other are not saved by halves.
        if (documents.Where(document => document.IsSaveBlocked).ToList() is { Count: > 0 } blocked)
        {
            await _dialogs.ShowErrorAsync("Fix the problems first", string.Join("\n", blocked.Select(document =>
                $"{document.Table.Title}: {document.ProblemLabel}. The first is: {document.State.Problems.First(problem => problem.IsError).Message}.")));
            return false;
        }

        var saved = new List<string>();
        var backups = 0;
        foreach (var document in documents)
        {
            try
            {
                var result = document.Document.Save();
                saved.Add(Path.GetFileName(result.Path));
                backups += result.BackupPath is null ? 0 : 1;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                var others = saved.Count == 0 ? "Nothing was written." : $"{string.Join(", ", saved)} was saved, and this one was not.";
                await _dialogs.ShowErrorAsync($"Could not save {document.Document.FileName}", $"{others}\n\n{ex.Message}");
                return false;
            }
        }

        StatusMessage = $"Saved {string.Join(", ", saved)} · encrypted with the same key"
            + (backups == 0 ? string.Empty : " · the first version is kept as .bak");
        return true;
    }

    [RelayCommand(CanExecute = nameof(HasDocument))]
    private async Task SaveCopy()
    {
        var document = Current!.Document;
        if (Current.IsSaveBlocked)
        {
            await SaveAsync([Current]);
            return;
        }

        if (await _dialogs.PickFileToSaveAsync("Save a copy as .0m", document.FileName, "0m", "DataSub table", _workspace?.Folder) is not { } path)
        {
            return;
        }

        // Picking the opened file itself is an ordinary save.
        if (string.Equals(Path.GetFullPath(path), document.FilePath, StringComparison.Ordinal))
        {
            await SaveAsync([Current]);
            return;
        }

        await TryAsync("Could not save the copy", () =>
        {
            document.SaveCopy(path);
            StatusMessage = $"Saved a copy as {path} · still editing {document.FileName}";
        });
    }

    // ---- XML --------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(HasDocument))]
    private async Task ExportXml()
    {
        var document = Current!.Document;
        if (await _dialogs.PickFileToSaveAsync("Export as XML", Path.ChangeExtension(document.FileName, "xml"), "xml", "XML document", null) is { } path)
        {
            await TryAsync("Could not export", () =>
            {
                SafeFile.Write(path, document.ToXml(), createBackup: false);
                StatusMessage = $"Exported {Path.GetFileName(path)} (not encrypted)";
            });
        }
    }

    [RelayCommand(CanExecute = nameof(HasDocument))]
    private async Task ImportXml()
    {
        var document = Current!;
        if (await _dialogs.PickFileToOpenAsync($"Import XML into {document.Table.Title}", "xml", "XML document", null) is { } path)
        {
            await TryAsync("Could not import", () =>
            {
                document.Document.ImportXml(File.ReadAllBytes(path));
                StatusMessage = $"Imported {Path.GetFileName(path)} · {document.ChangeLabel} · Undo takes it back";
            });
        }
    }

    private async Task TryAsync(string failure, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or DataSubFormatException)
        {
            await _dialogs.ShowErrorAsync(failure, ex.Message);
        }
    }

    // ---- The rest ---------------------------------------------------------------------------

    [RelayCommand]
    private void SelectView(EditorView view)
    {
        if (Current is { } document)
        {
            document.ActiveView = view;
        }
    }

    [RelayCommand]
    private void FocusSearch() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ClearRecent()
    {
        _settings.ClearRecent();
        ShowRecent();
    }

    private void ShowRecent()
    {
        RecentFolders.Clear();
        foreach (var folder in _settings.RecentFolders.Where(Directory.Exists))
        {
            RecentFolders.Add(new RecentFolderViewModel(folder, OpenPathAsync));
        }

        OnPropertyChanged(nameof(HasRecentFolders));
    }
}
