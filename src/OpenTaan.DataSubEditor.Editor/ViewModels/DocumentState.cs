using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Editor.ViewModels;

/// <summary>What is changed, wrong and searched for in a table at one moment, looked up by node and field.</summary>
public sealed class DocumentState
{
    private readonly HashSet<int> _changedNodes = [];
    private readonly HashSet<int> _changedBelow = [];
    private readonly HashSet<int> _errorNodes = [];
    private readonly HashSet<int> _matches;
    private readonly Dictionary<int, RecordChange> _changedFields = [];
    private readonly Dictionary<int, ValidationProblem> _fieldProblems = [];
    private readonly Dictionary<int, List<ValidationProblem>> _nodeProblems = [];

    public DocumentState(IReadOnlyList<RecordChange> changes, IReadOnlyList<ValidationProblem> problems, IEnumerable<RecordNode> matches, ReferenceCatalog catalog)
    {
        Changes = changes;
        Problems = problems;
        Catalog = catalog;
        _matches = [.. matches.Select(node => node.Id)];
        foreach (var change in changes)
        {
            _changedNodes.Add(change.Node.Id);
            foreach (var ancestor in change.Node.Ancestors())
            {
                _changedBelow.Add(ancestor.Id);
            }

            if (change.Field is { } field)
            {
                _changedFields.TryAdd(field.Id, change);
            }
        }

        foreach (var problem in problems)
        {
            ErrorCount += problem.IsError ? 1 : 0;
            if (problem.IsError)
            {
                _errorNodes.Add(problem.Node.Id);
            }

            if (problem.Field is { } field)
            {
                if (!_fieldProblems.TryGetValue(field.Id, out var known) || (problem.IsError && !known.IsError))
                {
                    _fieldProblems[field.Id] = problem;
                }
            }
            else
            {
                if (!_nodeProblems.TryGetValue(problem.Node.Id, out var ofNode))
                {
                    _nodeProblems.Add(problem.Node.Id, ofNode = []);
                }

                ofNode.Add(problem);
            }
        }
    }

    public static DocumentState Empty { get; } = new([], [], [], ReferenceCatalog.Empty);

    public IReadOnlyList<RecordChange> Changes { get; }

    public IReadOnlyList<ValidationProblem> Problems { get; }

    public ReferenceCatalog Catalog { get; }

    public int ErrorCount { get; }

    public int MatchCount => _matches.Count;

    public bool IsChanged(RecordNode node) => _changedNodes.Contains(node.Id);

    public bool HasChangesBelow(RecordNode node) => _changedBelow.Contains(node.Id);

    public bool HasError(RecordNode node) => _errorNodes.Contains(node.Id);

    public bool IsMatch(RecordNode node) => _matches.Contains(node.Id);

    public RecordChange? ChangeOf(RecordField field) => _changedFields.GetValueOrDefault(field.Id);

    public ValidationProblem? ProblemOf(RecordField field) => _fieldProblems.GetValueOrDefault(field.Id);

    /// <summary>The problems of a node itself, and not of one of its fields.</summary>
    public IReadOnlyList<ValidationProblem> ProblemsOf(RecordNode node) => _nodeProblems.GetValueOrDefault(node.Id) ?? [];

    /// <summary>A value as the user reads it: with what the number means or names.</summary>
    public string Display(RecordNode node, RecordField field, int longest = 60) =>
        WithMeaning(node, field, field.Value) ?? NodeLabels.OneLine(field.Value, longest);

    /// <summary>A value with what the number means or names, or null when it is only itself.</summary>
    public string? WithMeaning(RecordNode node, RecordField field, string value) =>
        (field.Definition?.MeaningOf(value) ?? Catalog.Describe(node, field, value)) is { } meaning ? $"{value} · {meaning}" : null;
}
