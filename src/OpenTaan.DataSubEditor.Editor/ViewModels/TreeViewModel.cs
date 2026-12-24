using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>One name and value beside the label of a tree row.</summary>
public sealed record Chip(string Name, string Value);

/// <summary>A visible row of the tree.</summary>
public sealed partial class TreeRowViewModel(TreeViewModel tree, RecordNode node) : ObservableObject
{
    private const int MostAttributes = 6;

    public RecordNode Node { get; } = node;

    public int Depth { get; internal set; }

    public double Indent => Depth * 18;

    public bool HasChildren => Node.Children.Count > 0;

    public bool IsExpanded => tree.IsExpanded(Node);

    public bool IsCollapsed => !IsExpanded;

    public string Label => NodeLabels.Label(Node);

    public string Title => NodeLabels.Title(Node);

    public bool HasTitle => Title.Length > 0;

    public IReadOnlyList<Chip> Chips => Node.Element is { } element
        ?
        [
            .. element.Summary
                .Where(name => name != element.TitleField)
                .Select(Node.FindField)
                .OfType<RecordField>()
                .Select(value => new Chip(value.Label, tree.State.Display(Node, value))),
        ]
        :
        [
            .. Node.Fields.Take(MostAttributes).Select(attribute => new Chip(attribute.Key, attribute.Value)),
            .. Node.Text.Length == 0 ? Array.Empty<Chip>() : [new Chip("text", NodeLabels.OneLine(Node.Text))],
        ];

    public string CountLabel => Node.Children.Count switch
    {
        0 => Node.Element is { IsSection: true } ? "empty" : string.Empty,
        var count when Node.Element is { IsSection: true } => count.ToString(),
        var count when IsExpanded => string.Empty,
        var count => $"({count})",
    };

    public bool IsChanged => tree.State.IsChanged(Node);

    /// <summary>Whether something below a closed row is changed.</summary>
    public bool HasHiddenChanges => !IsExpanded && !IsChanged && tree.State.HasChangesBelow(Node);

    public bool HasError => tree.State.HasError(Node);

    public bool IsMatch => tree.State.IsMatch(Node);

    [RelayCommand]
    private void Toggle() => tree.Toggle(Node);

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>
/// The tree of a table as the flat list of the rows that show, which a virtualised list can draw however many records
/// there are.
/// </summary>
public sealed class TreeViewModel
{
    private const int MostRowsAtFirst = 150;

    private readonly RecordNode _root;
    private readonly HashSet<int> _expanded = [];
    private Dictionary<int, TreeRowViewModel> _rows = [];

    public TreeViewModel(RecordNode root)
    {
        _root = root;
        foreach (var section in root.Children)
        {
            if (root.Children.Count == 1 || root.Children.Sum(other => other.Children.Count) <= MostRowsAtFirst)
            {
                _expanded.Add(section.Id);
            }
        }
    }

    public AvaloniaList<TreeRowViewModel> Rows { get; } = [];

    internal DocumentState State { get; private set; } = DocumentState.Empty;

    /// <summary>Raised when the rows were made again, so the list can show the selection again.</summary>
    public event EventHandler? RowsChanged;

    public bool IsExpanded(RecordNode node) => _expanded.Contains(node.Id);

    public TreeRowViewModel? RowOf(RecordNode? node) => node is null ? null : _rows.GetValueOrDefault(node.Id);

    public void Toggle(RecordNode node) => SetExpanded(node, !IsExpanded(node));

    public void SetExpanded(RecordNode node, bool expanded)
    {
        if (node.Children.Count != 0 && (expanded ? _expanded.Add(node.Id) : _expanded.Remove(node.Id)))
        {
            Rebuild();
        }
    }

    /// <summary>Opens everything above a node, so that it has a row.</summary>
    public void Reveal(RecordNode node)
    {
        var opened = false;
        foreach (var ancestor in node.Ancestors())
        {
            opened |= _expanded.Add(ancestor.Id);
        }

        if (opened)
        {
            Rebuild();
        }
    }

    internal void Refresh(DocumentState state)
    {
        State = state;
        Rebuild();
    }

    private void Rebuild()
    {
        var rows = new Dictionary<int, TreeRowViewModel>(_rows.Count);
        var wanted = new List<TreeRowViewModel>(_rows.Count);
        foreach (var section in _root.Children)
        {
            Add(section, 0);
        }

        _rows = rows;
        Rows.SyncTo(wanted);
        foreach (var row in wanted)
        {
            row.Refresh();
        }

        RowsChanged?.Invoke(this, EventArgs.Empty);

        void Add(RecordNode node, int depth)
        {
            // The same id can stand for another object after everything was replaced at once.
            var row = _rows.TryGetValue(node.Id, out var known) && ReferenceEquals(known.Node, node) ? known : new TreeRowViewModel(this, node);
            row.Depth = depth;
            rows[node.Id] = row;
            wanted.Add(row);
            if (_expanded.Contains(node.Id))
            {
                foreach (var child in node.Children)
                {
                    Add(child, depth + 1);
                }
            }
        }
    }
}
