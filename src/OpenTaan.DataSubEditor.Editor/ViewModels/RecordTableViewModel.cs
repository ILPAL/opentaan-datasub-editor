using System.Globalization;
using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>A kind of record the table can show.</summary>
public sealed partial class TableKind(RecordTableViewModel table, ElementDef element) : ObservableObject
{
    public ElementDef Element { get; } = element;

    public string Label => Element.Plural;

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [RelayCommand]
    private void Show() => table.ShowKind(Element);
}

/// <summary>A column: a field of the records, or, without one, where each record is.</summary>
public sealed partial class TableColumn(RecordTableViewModel table, FieldDef? field) : ObservableObject
{
    public FieldDef? Field { get; } = field;

    public string Header { get; } = field?.Label ?? "In";

    public string ToolTip { get; } = field is null ? "The record this one belongs to" : field.Hint is { } hint ? $"{field.Name}\n{hint}" : field.Name;

    public double Width { get; } = field is null ? 230 : Math.Max(ContentWidth(field), (field.Label.Length * 7.4) + 34);

    [ObservableProperty]
    public partial string SortMark { get; set; } = string.Empty;

    [RelayCommand]
    private void Sort() => table.SortBy(this);

    private static double ContentWidth(FieldDef field) => field switch
    {
        { IsMultiline: true } => 560,
        { IsText: true } => 190,
        { Reference: not RefKind.None } => 210,
        { Choices.Count: > 0 } => 130,
        { Type: FieldType.U32 or FieldType.I32 or FieldType.F32 } => 104,
        _ => 74,
    };
}

/// <summary>What a cell shows.</summary>
public readonly record struct CellInfo(string Text, bool IsChanged, bool HasError, bool IsMatch, string? ToolTip);

/// <summary>A row: one record.</summary>
public sealed class TableRowViewModel(RecordTableViewModel table, RecordNode node) : ObservableObject
{
    public RecordNode Node { get; } = node;

    public CellInfo Describe(TableColumn column) => table.Describe(Node, column);

    /// <summary>The value to edit in a cell, or null when the cell is not edited in place.</summary>
    public string? Editable(TableColumn column) =>
        column.Field is { } field && Node.FindField(field.Name) is { } value && !value.Value.Contains('\n') && !value.Value.Contains('\r')
            ? value.Value
            : null;

    public void Commit(TableColumn column, string value) => table.Commit(Node, column, value);

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>All records of one kind, wherever they are in the table, one to a row.</summary>
public sealed partial class RecordTableViewModel : ObservableObject
{
    private const int LongestCell = 160;

    private readonly DocumentViewModel _document;
    private Dictionary<int, TableRowViewModel> _rows = [];
    private DocumentState _state = DocumentState.Empty;
    private ElementDef _element;
    private TableColumn? _sorted;
    private bool _descending;

    public RecordTableViewModel(DocumentViewModel document)
    {
        _document = document;
        Kinds = [.. document.Table.Views.Select(view => new TableKind(this, view))];
        _element = document.Table.Views[0];
        ShowColumns();
    }

    public IReadOnlyList<TableKind> Kinds { get; }

    public bool HasSeveralKinds => Kinds.Count > 1;

    [ObservableProperty]
    public partial IReadOnlyList<TableColumn> Columns { get; set; } = [];

    public AvaloniaList<TableRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    public partial string CountLabel { get; set; } = string.Empty;

    /// <summary>Raised when the rows were made again, so the list can show the selection again.</summary>
    public event EventHandler? RowsChanged;

    public TableRowViewModel? RowOf(RecordNode? node) => node is null ? null : _rows.GetValueOrDefault(node.Id);

    public void ShowKind(ElementDef element)
    {
        if (_element != element)
        {
            _element = element;
            _sorted = null;
            ShowColumns();
            Rebuild();
        }
    }

    /// <summary>Shows the kind a record is of, where the table offers it.</summary>
    internal void ShowKindOf(RecordNode? node)
    {
        if (node?.Element is { } element && _document.Table.Views.Contains(element))
        {
            ShowKind(element);
        }
    }

    public void SortBy(TableColumn column)
    {
        // Up, down, and then the order of the file again.
        (_sorted, _descending) = _sorted != column ? (column, false) : _descending ? (null, false) : (column, true);
        foreach (var other in Columns)
        {
            other.SortMark = other != _sorted ? string.Empty : _descending ? "▼" : "▲";
        }

        Rebuild();
    }

    internal void Refresh(DocumentState state)
    {
        _state = state;
        Rebuild();
    }

    internal CellInfo Describe(RecordNode node, TableColumn column)
    {
        if (column.Field is not { } definition)
        {
            return new CellInfo(Place(node), false, false, false, null);
        }

        if (node.FindField(definition.Name) is not { } field)
        {
            return new CellInfo(string.Empty, false, false, false, null);
        }

        var text = _state.Display(node, field, LongestCell);
        var problem = _state.ProblemOf(field);
        return new CellInfo(
            text,
            _state.ChangeOf(field) is not null,
            problem?.IsError == true,
            _document.SearchText.Length > 0 && Contains(field, text),
            problem?.Message ?? (text.Length * 8 > column.Width ? field.Value.Length > text.Length ? field.Value : text : null));
    }

    internal void Commit(RecordNode node, TableColumn column, string value)
    {
        if (node.FindField(column.Field!.Name) is { } field && field.Value != value)
        {
            _document.Execute(SetTextCommand.Value(field, value));
            _document.Document.History.BreakMerge();
        }
    }

    private void ShowColumns()
    {
        foreach (var kind in Kinds)
        {
            kind.IsActive = kind.Element == _element;
        }

        // Records that all sit in one section need no column to say so.
        var isTop = _document.Table.Root.ChildParts.SelectMany(part => part.Elements).SelectMany(section => section.ChildParts).Any(part => part.Elements.Contains(_element));
        List<FieldDef> fields = [.. _element.Columns];
        if (_element.MapKey is { } key && _element.IdField is null)
        {
            fields.Insert(0, key);
        }

        Columns = [.. isTop ? Array.Empty<TableColumn>() : [new TableColumn(this, null)], .. fields.Select(field => new TableColumn(this, field))];
    }

    private void Rebuild()
    {
        var records = _document.Document.Root.DescendantsAndSelf().Where(node => node.Element == _element).ToList();
        var shown = records;
        if (_document.SearchText.Length > 0)
        {
            // The selected record stays, so that editing it does not make it disappear.
            shown = [.. records.Where(node => node == _document.SelectedNode || Matches(node))];
        }

        if (_sorted is { } column)
        {
            var sorted = column.Field is { IsText: false } number
                ? shown.OrderBy(node => SortNumber(node, number))
                : shown.OrderBy(node => column.Field is { } text ? node.GetValue(text.Name) : Place(node), StringComparer.CurrentCultureIgnoreCase);
            shown = [.. sorted];
            if (_descending)
            {
                shown.Reverse();
            }
        }

        var rows = new Dictionary<int, TableRowViewModel>(shown.Count);
        var wanted = new List<TableRowViewModel>(shown.Count);
        foreach (var node in shown)
        {
            var row = _rows.TryGetValue(node.Id, out var known) && ReferenceEquals(known.Node, node) ? known : new TableRowViewModel(this, node);
            rows[node.Id] = row;
            wanted.Add(row);
        }

        _rows = rows;
        Rows.SyncTo(wanted);
        foreach (var row in wanted)
        {
            row.Refresh();
        }

        CountLabel = shown.Count == records.Count
            ? $"{records.Count} {_element.Plural.ToLower(CultureInfo.CurrentCulture)}"
            : $"{shown.Count} of {records.Count} {_element.Plural.ToLower(CultureInfo.CurrentCulture)}";
        RowsChanged?.Invoke(this, EventArgs.Empty);
    }

    private bool Matches(RecordNode node) => node.Fields.Any(field => Contains(field, _state.Display(node, field)));

    private bool Contains(RecordField field, string display) =>
        field.Value.Contains(_document.SearchText, StringComparison.OrdinalIgnoreCase)
        || display.Contains(_document.SearchText, StringComparison.OrdinalIgnoreCase);

    // The records above it, below their section: "Weapon 1 › Shot 2".
    private static string Place(RecordNode node)
    {
        var above = node.Ancestors().Where(ancestor => ancestor.Element is { IsSection: false } && ancestor.Parent is not null).ToList();
        return above.Count == 1 ? NodeLabels.Full(above[0]) : string.Join(" › ", above.AsEnumerable().Reverse().Select(NodeLabels.Label));
    }

    private static double SortNumber(RecordNode node, FieldDef definition) =>
        node.GetValue(definition.Name) is { } text && definition.TryParse(text, out var bits)
            ? definition.Type switch
            {
                FieldType.F32 => BitConverter.UInt32BitsToSingle(bits),
                FieldType.I32 => unchecked((int)bits),
                _ => bits,
            }
            : double.NegativeInfinity;
}
