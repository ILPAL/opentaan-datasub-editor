using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>A card in the Changes tab, with what there was and what there is.</summary>
public sealed partial class ChangeItemViewModel(DocumentViewModel document, RecordChange change) : ObservableObject
{
    public string Path { get; } = change.Path;

    public string Kind { get; } = change.Kind switch
    {
        ChangeKind.ValueChanged => "Value changed",
        ChangeKind.FieldRenamed => "Attribute renamed",
        ChangeKind.FieldAdded => change.Field?.Definition is null ? "Attribute added" : "Value added",
        ChangeKind.FieldRemoved => change.Node.IsFreeForm ? "Attribute removed" : "Value removed",
        ChangeKind.NodeRenamed => "Element renamed",
        ChangeKind.TextChanged => "Text changed",
        ChangeKind.Added => "Added",
        ChangeKind.Removed => "Removed",
        ChangeKind.Moved => "Moved",
        _ => "Order changed",
    };

    public string? RemovedLine { get; } = Line(document, change, change.Before);

    public string? AddedLine { get; } = Line(document, change, change.After);

    public bool HasRemovedLine => RemovedLine is not null;

    public bool HasAddedLine => AddedLine is not null;

    [RelayCommand]
    private void Revert() => document.Execute(change.CreateRevertCommand());

    [RelayCommand]
    private void Go() => document.Show(change.Node);

    private static string? Line(DocumentViewModel document, RecordChange change, string? value) =>
        value is null ? null
        : change.Kind is ChangeKind.ValueChanged or ChangeKind.FieldAdded ? $"{change.Field!.Label}: {(value.Length == 0 ? "(empty)" : document.State.WithMeaning(change.Node, change.Field, value) ?? value)}"
        : change.Kind == ChangeKind.TextChanged && value.Length == 0 ? "(empty)"
        : value;
}

/// <summary>A row of the Problems panel.</summary>
public sealed partial class ProblemItemViewModel(DocumentViewModel document, ValidationProblem problem) : ObservableObject
{
    public string Message => problem.Message;

    public string Location => NodeLabels.Title(problem.Node) is { Length: > 0 } title ? $"{problem.Location} · {title}" : problem.Location;

    public bool IsError => problem.IsError;

    public bool IsWarning => !IsError;

    [RelayCommand]
    private void Go() => document.Show(problem.Node);
}
