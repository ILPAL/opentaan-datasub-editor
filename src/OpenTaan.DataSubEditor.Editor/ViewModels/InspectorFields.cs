using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>A known value of a field, as the list of choices shows it.</summary>
public sealed record ChoiceItem(string Value, string Label);

/// <summary>Something a field can name, as the picker shows it.</summary>
public sealed record PickItem(string Id, string Name);

/// <summary>
/// A field of the selected record. When another record of the same kind is selected the same field shows its value, so
/// moving through a table does not make every control again.
/// </summary>
public sealed partial class FieldViewModel : ObservableObject
{
    private const int MostPicks = 300;

    private readonly DocumentViewModel _document;
    private RecordNode _node;
    private RecordField _field;

    public FieldViewModel(DocumentViewModel document, RecordNode node, RecordField field)
    {
        _document = document;
        _node = node;
        _field = field;
        Definition = field.Definition!;
        Choices = [.. Definition.Choices.Select(choice => new ChoiceItem(choice.Value, $"{choice.Value} · {choice.Meaning}"))];
    }

    public FieldDef Definition { get; }

    public string Label => Definition.Label;

    public string Name => Definition.Name;

    public string? Hint => Definition.Hint;

    public bool HasHint => Hint is not null;

    public string Value
    {
        get => _field.Value;
        set
        {
            // A control that is being taken away can say null.
            if (value is null)
            {
                return;
            }

            var text = AcceptsReturn ? WithLineBreaks(value) : value;
            if (text != _field.Value)
            {
                _document.Execute(SetTextCommand.Value(_field, text));
            }
        }
    }

    public IReadOnlyList<ChoiceItem> Choices { get; }

    public bool HasChoices => Choices.Count > 0;

    public ChoiceItem? SelectedChoice
    {
        get => Choices.FirstOrDefault(choice => choice.Value == Value);
        set
        {
            if (value is not null)
            {
                Value = value.Value;
            }
        }
    }

    // ---- Texts ------------------------------------------------------------------------------

    public bool AcceptsReturn => Definition.IsMultiline || HasLineBreak(_field.Value);

    public double MinHeight => AcceptsReturn ? 72 : 34;

    /// <summary>The line break Enter types: the kind the text already has, and the client's usual one otherwise.</summary>
    public string NewLine => HasLineBreak(_field.Value) && !_field.Value.Contains("\r\n", StringComparison.Ordinal) ? "\n" : "\r\n";

    // ---- What it names ----------------------------------------------------------------------

    public bool IsReference => Definition.Reference != RefKind.None && Definition.ReferenceWhen?.Invoke(_node) != false;

    public string? ReferenceName => _document.State.Catalog.Describe(_node, _field);

    public bool HasReferenceName => ReferenceName is not null;

    [ObservableProperty]
    public partial string PickText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<PickItem> Picks { get; set; } = [];

    partial void OnPickTextChanged(string value) => ShowPicks();

    /// <summary>Lists what the field can name, for the picker that opens.</summary>
    public void ShowPicks() => Picks =
    [
        .. _document.State.Catalog.All(Definition.Reference)
            .Select(entry => new PickItem(Definition.Format(entry.Key), entry.Value))
            .Where(item => item.Id.Contains(PickText, StringComparison.Ordinal) || item.Name.Contains(PickText, StringComparison.CurrentCultureIgnoreCase))
            .Take(MostPicks),
    ];

    [RelayCommand]
    private void GoToReference()
    {
        if (ReferenceCatalog.NamedId(_node, _field) is { } id)
        {
            _document.Host.GoTo(Definition.Reference, id);
        }
    }

    // ---- Changes and problems ---------------------------------------------------------------

    public bool IsChanged => _document.State.ChangeOf(_field) is not null;

    public string? Before => _document.State.ChangeOf(_field) is { Kind: ChangeKind.ValueChanged, Before: { } before }
        ? before.Length == 0 ? "(empty)" : NodeLabels.OneLine(before)
        : null;

    [RelayCommand]
    private void Revert()
    {
        if (_document.State.ChangeOf(_field) is { } change)
        {
            _document.Execute(change.CreateRevertCommand());
        }
    }

    public string? Error => _document.State.ProblemOf(_field) is { IsError: true } problem ? problem.Message : null;

    public string? Warning => _document.State.ProblemOf(_field) is { IsError: false } problem ? problem.Message : null;

    public bool HasError => Error is not null;

    public bool HasWarning => Warning is not null;

    internal bool CanShow(RecordField field) => field.Definition == Definition;

    internal void Show(RecordNode node, RecordField field)
    {
        _node = node;
        _field = field;
        OnPropertyChanged(string.Empty);
    }

    private static bool HasLineBreak(string text) => text.Contains('\n') || text.Contains('\r');

    // A pasted text can bring the other kind of line break; the text keeps the kind it has.
    private string WithLineBreaks(string text) => NewLine == "\n" ? text : text.ReplaceLineEndings("\r\n");
}

/// <summary>An attribute of a free-form node, whose name can be edited as well.</summary>
public sealed partial class AttributeViewModel(DocumentViewModel document, RecordNode node, RecordField attribute) : ObservableObject
{
    public RecordField Field => attribute;

    public string Key
    {
        get => attribute.Key;
        set
        {
            if (value is not null && value != attribute.Key)
            {
                document.Execute(SetTextCommand.Key(attribute, value));
            }
        }
    }

    public string Value
    {
        get => attribute.Value;
        set
        {
            if (value is not null && value != attribute.Value)
            {
                document.Execute(SetTextCommand.Value(attribute, value));
            }
        }
    }

    public bool IsChanged => document.State.ChangeOf(attribute) is not null;

    public string? Error => document.State.ProblemOf(attribute)?.Message;

    public bool HasError => Error is not null;

    [RelayCommand]
    private void Remove() => document.Execute(new RemoveFieldCommand(node, attribute));

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>A child in the list of the inspector.</summary>
public sealed partial class ChildViewModel(DocumentViewModel document, RecordNode node) : ObservableObject
{
    public RecordNode Node => node;

    public string Label => NodeLabels.Label(node);

    public string Title => NodeLabels.Title(node) is { Length: > 0 } title ? title
        : node.Element is { } element ? string.Join("  ", element.Summary.Select(node.FindField).OfType<RecordField>().Select(value => document.State.Display(node, value)))
        : string.Join("  ", node.Fields.Select(attribute => $"{attribute.Key}={attribute.Value}"));

    public bool IsChanged => document.State.IsChanged(node);

    [RelayCommand]
    private void Go() => document.Select(node);

    internal void Refresh() => OnPropertyChanged(string.Empty);
}

/// <summary>A kind of record that can be added to the selected one.</summary>
public sealed partial class AddOption(DocumentViewModel document, RecordNode parent, ElementDef? kind) : ObservableObject
{
    public ElementDef? Kind => kind;

    public string Label => $"Add {(kind is null ? "element" : char.ToLowerInvariant(kind.Label[0]) + kind.Label[1..])}";

    [RelayCommand]
    private void Add()
    {
        document.Execute(StructureEdits.Add(parent, kind, out var added));
        document.Select(added);
    }
}
