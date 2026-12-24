using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>The panel on the right: every value of the selected record, and what can be done with it.</summary>
public sealed partial class InspectorViewModel(DocumentViewModel document) : ObservableObject
{
    public RecordNode? Node { get; private set; }

    public bool HasSelection => Node is not null;

    public bool HasNoSelection => Node is null;

    public string Label => Node is null ? string.Empty : NodeLabels.Label(Node);

    public string Title => Node is null ? string.Empty : NodeLabels.Title(Node);

    public bool HasTitle => Title.Length > 0;

    public string Path => Node is null ? string.Empty : NodeLabels.Path(Node);

    public string? Hint => Node?.Element?.Hint;

    public bool HasHint => Hint is not null;

    /// <summary>The problems of the record itself, one to a line.</summary>
    public string Problems => Node is null ? string.Empty : string.Join("\n", document.State.ProblemsOf(Node).Select(problem => problem.Message));

    public bool HasProblems => Problems.Length > 0;

    // ---- Records ----------------------------------------------------------------------------

    [ObservableProperty]
    public partial IReadOnlyList<FieldViewModel> Fields { get; set; } = [];

    // ---- Free-form nodes --------------------------------------------------------------------

    public bool IsFreeForm => Node?.IsFreeForm == true;

    public string Name
    {
        get => Node?.Name ?? string.Empty;
        set
        {
            if (Node is { IsFreeForm: true } node && value is not null && value != node.Name)
            {
                document.Execute(SetTextCommand.Name(node, value));
            }
        }
    }

    public string Text
    {
        get => Node?.Text ?? string.Empty;
        set
        {
            if (Node is { IsFreeForm: true } node && value is not null && value != node.Text)
            {
                document.Execute(SetTextCommand.Text(node, value));
            }
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<AttributeViewModel> Attributes { get; set; } = [];

    [RelayCommand]
    private void AddAttribute()
    {
        if (Node is { IsFreeForm: true } node)
        {
            var name = "name";
            for (var number = 2; node.FindField(name) is not null; number++)
            {
                name = $"name{number}";
            }

            document.Execute(new InsertFieldCommand(node, new RecordField(name, string.Empty)));
        }
    }

    // ---- Children ---------------------------------------------------------------------------

    [ObservableProperty]
    public partial IReadOnlyList<ChildViewModel> Children { get; set; } = [];

    public bool HasChildren => Children.Count > 0;

    [ObservableProperty]
    public partial IReadOnlyList<AddOption> AddOptions { get; set; } = [];

    public string ChildrenHeader => Children.Count == 0 ? "Holds nothing" : $"Holds {Children.Count}";

    public bool CanHoldChildren => HasChildren || AddOptions.Count > 0;

    // ---- What can be done -------------------------------------------------------------------

    public bool CanDuplicate => Node is not null && StructureEdits.CanDuplicate(Node);

    public bool CanDelete => Node is not null && StructureEdits.CanDelete(Node);

    public bool CanMoveUp => Node is not null && StructureEdits.Shift(Node, -1) is not null;

    public bool CanMoveDown => Node is not null && StructureEdits.Shift(Node, 1) is not null;

    public bool HasActions => CanDuplicate || CanDelete;

    public bool CanToggleListed => Node is not null && StructureEdits.IsListed(Node) is not null;

    public string ListedLabel => Node is not null && StructureEdits.IsListed(Node) == true ? "Take off the shop's list" : "List in the shop";

    [RelayCommand(CanExecute = nameof(CanDuplicate))]
    private void Duplicate()
    {
        if (CanDuplicate)
        {
            document.Execute(StructureEdits.Duplicate(Node!, out var copy));
            document.Select(copy);
        }
    }

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        if (!CanDelete)
        {
            return;
        }

        // The next record is selected, or the one before, or what held it.
        var (node, parent, index) = (Node!, Node!.Parent!, Node!.IndexInParent);
        document.Execute(new RemoveNodeCommand(node));
        document.Select(parent.Children.Count == 0 ? parent : parent.Children[Math.Min(index, parent.Children.Count - 1)]);
    }

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => Move(-1);

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => Move(1);

    [RelayCommand(CanExecute = nameof(CanToggleListed))]
    private void ToggleListed()
    {
        if (Node is { } node && StructureEdits.ToggleListed(node) is { } command)
        {
            document.Execute(command);
            document.Select(node);
        }
    }

    private void Move(int by)
    {
        if (Node is { } node && StructureEdits.Shift(node, by) is { } command)
        {
            document.Execute(command);
            document.Select(node);
        }
    }

    // ---- Refresh ----------------------------------------------------------------------------

    /// <summary>Shows a node, or the same one again after an edit. Controls stay where they can, and with them the focus.</summary>
    internal void Show(RecordNode? node)
    {
        var isSame = ReferenceEquals(node, Node);
        Node = node;
        ShowFields(node);

        if (isSame && node is not null && Attributes.Select(attribute => attribute.Field).SequenceEqual(node.IsFreeForm ? node.Fields : []))
        {
            foreach (var attribute in Attributes)
            {
                attribute.Refresh();
            }
        }
        else
        {
            Attributes = node is { IsFreeForm: true } ? [.. node.Fields.Select(field => new AttributeViewModel(document, node, field))] : [];
        }

        if (isSame && node is not null && Children.Select(child => child.Node).SequenceEqual(node.Children))
        {
            foreach (var child in Children)
            {
                child.Refresh();
            }
        }
        else
        {
            Children = node is null ? [] : [.. node.Children.Select(child => new ChildViewModel(document, child))];
        }

        List<Core.Schema.ElementDef?> kinds = node is null ? [] : node.IsFreeForm ? [null] : [.. StructureEdits.Addable(node)];
        if (!isSame || !AddOptions.Select(option => option.Kind).SequenceEqual(kinds))
        {
            AddOptions = node is null ? [] : [.. kinds.Select(kind => new AddOption(document, node, kind))];
        }

        OnPropertyChanged(string.Empty);
        DuplicateCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        ToggleListedCommand.NotifyCanExecuteChanged();
    }

    private void ShowFields(RecordNode? node)
    {
        if (node is null || node.IsFreeForm)
        {
            Fields = [];
            return;
        }

        if (Fields.Count == node.Fields.Count && Fields.Zip(node.Fields).All(pair => pair.First.CanShow(pair.Second)))
        {
            for (var i = 0; i < Fields.Count; i++)
            {
                Fields[i].Show(node, node.Fields[i]);
            }
        }
        else
        {
            Fields = [.. node.Fields.Select(field => new FieldViewModel(document, node, field))];
        }
    }
}
