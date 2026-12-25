using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

public enum EditorView
{
    Tree,
    Table,
    Xml,
    Changes,
}

/// <summary>One opened table: its views, its selection, its search and its undo history.</summary>
public sealed partial class DocumentViewModel : ObservableObject
{
    private int _matchIndex = -1;
    private int _xmlRevision = -1;

    public DocumentViewModel(IWorkspaceHost host, DataSubDocument document)
    {
        Host = host;
        Document = document;
        Tree = new TreeViewModel(document.Root);
        Inspector = new InspectorViewModel(this);
        Records = new RecordTableViewModel(this);
        document.Changed += (_, _) => Refresh();
    }

    internal IWorkspaceHost Host { get; }

    public DataSubDocument Document { get; }

    public TableDef Table => Document.Table;

    public DocumentState State { get; private set; } = DocumentState.Empty;

    public TreeViewModel Tree { get; }

    public RecordTableViewModel Records { get; }

    public InspectorViewModel Inspector { get; }

    public string KeyText => $"0x{Document.Wrapping.ScrambleKey:X8}";

    public string FormatText => $"DataSub .0m · {(Document.Wrapping.Compressed ? "zlib + " : string.Empty)}XOR key stream";

    // ---- Events for the view ----------------------------------------------------------------

    /// <summary>The views should show the selected record, scrolled to where it can be seen.</summary>
    public event EventHandler? SelectionRevealed;

    // ---- Observable state -------------------------------------------------------------------

    public RecordNode? SelectedNode { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreeView), nameof(IsTableView), nameof(IsXmlView), nameof(IsChangesView))]
    public partial EditorView ActiveView { get; set; } = EditorView.Tree;

    [ObservableProperty]
    public partial string XmlText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<ChangeItemViewModel> Changes { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ProblemItemViewModel> Problems { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges), nameof(HasNoChanges), nameof(ChangeLabel))]
    public partial int ChangeCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave), nameof(IsSaveBlocked), nameof(ProblemLabel), nameof(SaveBlockedLabel))]
    public partial int ErrorCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems), nameof(HasNoProblems), nameof(ProblemLabel))]
    public partial int ProblemCount { get; set; }

    [ObservableProperty]
    public partial string UndoToolTip { get; set; } = "Nothing to undo";

    [ObservableProperty]
    public partial string RedoToolTip { get; set; } = "Nothing to redo";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText))]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SearchStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsReplaceVisible { get; set; }

    [ObservableProperty]
    public partial string ReplaceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ReplaceWholeValue { get; set; } = true;

    public bool IsTreeView => ActiveView == EditorView.Tree;

    public bool IsTableView => ActiveView == EditorView.Table;

    public bool IsXmlView => ActiveView == EditorView.Xml;

    public bool IsChangesView => ActiveView == EditorView.Changes;

    public bool HasChanges => ChangeCount > 0;

    public bool HasNoChanges => ChangeCount == 0;

    public bool HasProblems => ProblemCount > 0;

    public bool HasNoProblems => ProblemCount == 0;

    public bool CanSave => ErrorCount == 0;

    public bool IsSaveBlocked => ErrorCount > 0;

    public bool HasSearchText => SearchText.Length > 0;

    public string ChangeLabel => ChangeCount switch
    {
        0 => "No unsaved changes",
        1 => "1 unsaved change",
        var count => $"{count} unsaved changes",
    };

    public string ProblemLabel => ProblemCount == 0 ? "Valid"
        : ErrorCount > 0 ? $"{ErrorCount} error{(ErrorCount == 1 ? string.Empty : "s")}"
        : $"{ProblemCount} warning{(ProblemCount == 1 ? string.Empty : "s")}";

    public string SaveBlockedLabel => ErrorCount == 1 ? "Fix 1 problem to save" : $"Fix {ErrorCount} problems to save";

    partial void OnActiveViewChanged(EditorView value)
    {
        if (value == EditorView.Table)
        {
            Records.ShowKindOf(SelectedNode);
        }

        RefreshView();
        SelectionRevealed?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSearchTextChanged(string value)
    {
        _matchIndex = -1;
        Refresh();
    }

    // ---- Editing ----------------------------------------------------------------------------

    public void Execute(IEditCommand command) => Document.Execute(command);

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        var description = Document.History.UndoDescription;
        if (Document.History.Undo())
        {
            Host.Report($"Undid: {description}");
        }
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        var description = Document.History.RedoDescription;
        if (Document.History.Redo())
        {
            Host.Report($"Redid: {description}");
        }
    }

    private bool CanUndo() => Document.History.CanUndo;

    private bool CanRedo() => Document.History.CanRedo;

    [RelayCommand]
    private void DiscardAllChanges()
    {
        Document.DiscardChanges();
        Host.Report("All changes discarded (Undo brings them back)");
    }

    // ---- Selection --------------------------------------------------------------------------

    /// <summary>Selects a record, opens the tree down to it, and scrolls to it.</summary>
    public void Select(RecordNode node)
    {
        SetSelected(node);
        Tree.Reveal(node);
        if (ActiveView == EditorView.Table)
        {
            Records.ShowKindOf(node);
            if (Records.RowOf(node) is null)
            {
                Records.Refresh(State);
            }
        }

        SelectionRevealed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Selects a record the user picked in a list, which already shows it.</summary>
    public void SelectShown(RecordNode node) => SetSelected(node);

    /// <summary>Selects a record in a view that shows records; the XML and the changes do not.</summary>
    public void Show(RecordNode node)
    {
        if (node.Root != Document.Root || node.Parent is null)
        {
            return;
        }

        if (ActiveView is EditorView.Xml or EditorView.Changes || (ActiveView == EditorView.Table && !Table.Views.Contains(node.Element!)))
        {
            ActiveView = EditorView.Tree;
        }

        Select(node);
    }

    private void SetSelected(RecordNode? node)
    {
        if (!ReferenceEquals(node, SelectedNode))
        {
            Document.History.BreakMerge();
            SelectedNode = node;
            OnPropertyChanged(nameof(SelectedNode));
        }

        Inspector.Show(node);
    }

    // ---- Search -----------------------------------------------------------------------------

    [RelayCommand]
    private void FindNext() => StepMatch(1);

    [RelayCommand]
    private void FindPrevious() => StepMatch(-1);

    [RelayCommand]
    private void ToggleReplace() => IsReplaceVisible = !IsReplaceVisible;

    [RelayCommand]
    private void ReplaceAll()
    {
        if (SearchText.Length == 0)
        {
            return;
        }

        var command = TreeSearch.CreateReplaceAllCommand(Document.Root.DescendantsAndSelf(), SearchText, ReplaceText, ReplaceWholeValue);
        if (command is null)
        {
            Host.Report(ReplaceWholeValue ? $"No value is exactly \"{SearchText}\"" : $"No value contains \"{SearchText}\"");
            return;
        }

        Execute(command);
        Host.Report($"Replaced {command.Count} value{(command.Count == 1 ? string.Empty : "s")}");
    }

    private void StepMatch(int direction)
    {
        // The table steps through the rows it shows, which it finds by what they display as well.
        IReadOnlyList<RecordNode> found = SearchText.Length == 0 ? []
            : IsTableView ? [.. Records.Rows.Select(row => row.Node)]
            : TreeSearch.Find(Document.Root, SearchText);
        if (found.Count == 0)
        {
            return;
        }

        _matchIndex = _matchIndex < 0 && direction < 0 ? found.Count - 1 : (_matchIndex + direction + found.Count) % found.Count;
        Show(found[_matchIndex]);
        ShowSearchStatus();
    }

    // ---- Refresh ----------------------------------------------------------------------------

    /// <summary>Works out changes and problems again and updates every view.</summary>
    public void Refresh()
    {
        var catalog = Host.CatalogFor(Document);
        State = new DocumentState(Document.GetChanges(), Document.Validate(catalog), TreeSearch.Find(Document.Root, SearchText), catalog);

        ChangeCount = State.Changes.Count;
        ErrorCount = State.ErrorCount;
        ProblemCount = State.Problems.Count;
        Problems = [.. State.Problems.OrderByDescending(problem => problem.IsError).Select(problem => new ProblemItemViewModel(this, problem))];

        // Undo can take the selected record away, or put another object in its place.
        if (SelectedNode is { } selected && selected.Root != Document.Root)
        {
            SetSelected(Document.Root.DescendantsAndSelf().FirstOrDefault(node => node.Id == selected.Id) ?? Document.Root.Children[0]);
        }
        else
        {
            Inspector.Show(SelectedNode);
        }

        RefreshView();
        ShowSearchStatus();

        var history = Document.History;
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        UndoToolTip = history.UndoDescription is { } undo ? $"Undo {undo}" : "Nothing to undo";
        RedoToolTip = history.RedoDescription is { } redo ? $"Redo {redo}" : "Nothing to redo";
    }

    // Only the view that shows is brought up to date; the others are when they are opened.
    private void RefreshView()
    {
        switch (ActiveView)
        {
            case EditorView.Tree:
                Tree.Refresh(State);
                break;
            case EditorView.Table:
                Records.Refresh(State);
                break;
            case EditorView.Changes:
                Changes = [.. State.Changes.Select(change => new ChangeItemViewModel(this, change))];
                break;
            case EditorView.Xml when _xmlRevision != Document.Revision:
                try
                {
                    XmlText = System.Text.Encoding.UTF8.GetString(Document.ToXml());
                }
                catch (InvalidOperationException ex)
                {
                    XmlText = $"<!-- The table cannot be shown as XML: {ex.Message} -->";
                }

                _xmlRevision = Document.Revision;
                break;
        }
    }

    private void ShowSearchStatus()
    {
        var count = IsTableView ? Records.Rows.Count : State.MatchCount;
        SearchStatus = SearchText.Length == 0 ? string.Empty
            : count == 0 ? "No matches"
            : _matchIndex >= 0 ? $"{_matchIndex + 1} of {count}"
            : IsTableView ? Records.CountLabel
            : $"{count} match{(count == 1 ? string.Empty : "es")}";
    }
}
