using System.Text.RegularExpressions;
using OpenTaan.DataSubEditor.Core.Codec;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Validation;

/// <summary>One pass over a table, collecting what is wrong with it.</summary>
internal sealed class ValidationRun(RecordNode root, TreeSnapshot? original, ReferenceCatalog catalog)
{
    public RecordNode Root => root;

    public TreeSnapshot? Original => original;

    public ReferenceCatalog Catalog => catalog;

    public List<ValidationProblem> Problems { get; } = [];

    public void Error(string message, RecordNode node, RecordField? field = null) => Problems.Add(new(ProblemSeverity.Error, message, node, field));

    public void Warn(string message, RecordNode node, RecordField? field = null) => Problems.Add(new(ProblemSeverity.Warning, message, node, field));

    /// <summary>The records of a kind anywhere in the table.</summary>
    public IEnumerable<RecordNode> All(ElementDef element) => root.DescendantsAndSelf().Where(node => node.Element == element);
}

/// <summary>Checks a table: that it can be saved, and that what it says makes sense to the client.</summary>
public static partial class Validator
{
    /// <param name="table">The table's schema.</param>
    /// <param name="root">The table.</param>
    /// <param name="original">The table as it was opened, to notice edits the client would trip over.</param>
    /// <param name="catalog">What is known of this table and the others.</param>
    public static IReadOnlyList<ValidationProblem> Validate(TableDef table, RecordNode root, TreeSnapshot? original = null, ReferenceCatalog? catalog = null)
    {
        var run = new ValidationRun(root, original, catalog ?? ReferenceCatalog.Of(root));
        var identities = new Dictionary<(object Group, int ParentId), HashSet<string>>();
        var objects = 0;
        foreach (var node in root.DescendantsAndSelf())
        {
            if (node.Element is not { } element)
            {
                CheckFreeNode(run, node);
                continue;
            }

            objects += element.ClassName is null ? 0 : 1;
            CheckFields(run, node);
            CheckIdentity(run, node, element, identities);
        }

        if (objects > ObjectMarkers.MostObjects)
        {
            run.Error($"The table holds {objects} objects; the format can number {ObjectMarkers.MostObjects}", root);
        }

        table.Validate?.Invoke(run);
        return run.Problems;
    }

    /// <summary>The <c>%d</c> and <c>%s</c> the client fills in, in order.</summary>
    internal static string[] Placeholders(string text) =>
        [.. PlaceholderPattern().Matches(text).Select(match => match.Value).Where(value => value != "%%")];

    private static void CheckFields(ValidationRun run, RecordNode node)
    {
        foreach (var field in node.Fields)
        {
            var definition = field.Definition!;
            if (definition.Check(field.Value) is { } problem)
            {
                run.Error(problem, node, field);
                continue;
            }

            if (definition.Reference != RefKind.None
                && ReferenceCatalog.NamedId(node, field) is { } id
                && run.Catalog.Covers(definition.Reference)
                && run.Catalog.Find(definition.Reference, id) is null)
            {
                var (name, file) = ReferenceCatalog.Where(definition.Reference);
                run.Warn($"{definition.Label} {field.Value} is not {name} in {file}", node, field);
            }

            if (definition.IsFormat && run.Original?.ValueOf(node, field) is { } before && before != field.Value)
            {
                var (was, now) = (Placeholders(before), Placeholders(field.Value));
                if (!was.SequenceEqual(now))
                {
                    run.Warn($"The client fills in {Names(was)} here, and the text now has {Names(now)}; this can crash it", node, field);
                }
            }
        }

        static string Names(string[] placeholders) => placeholders.Length == 0 ? "nothing" : string.Join(" ", placeholders);
    }

    private static void CheckIdentity(ValidationRun run, RecordNode node, ElementDef element, Dictionary<(object, int), HashSet<string>> identities)
    {
        if (element.Unique == UniqueScope.None || element.IdentityOf(node) is not { } identity)
        {
            return;
        }

        var scope = (element.UniqueGroup, element.Unique == UniqueScope.Parent ? node.Parent?.Id ?? 0 : 0);
        if (!identities.TryGetValue(scope, out var used))
        {
            identities.Add(scope, used = []);
        }

        var field = node.FindField(element.MapKey?.Name ?? string.Empty) ?? node.FindField(element.IdField!)!;
        var canonical = field.Definition!.TryParse(identity, out var bits) ? field.Definition.Format(bits) : identity;
        if (!used.Add(canonical))
        {
            run.Error($"{field.Label} \"{NodeLabels.OneLine(identity)}\" is used twice", node, field);
        }
    }

    private static void CheckFreeNode(ValidationRun run, RecordNode node)
    {
        if (string.IsNullOrWhiteSpace(node.Name))
        {
            run.Error("The element has no name", node);
        }

        foreach (var field in node.Fields.Where(field => string.IsNullOrWhiteSpace(field.Key)))
        {
            run.Error("An attribute has no name", node, field);
        }

        if (node.Ancestors().TakeWhile(ancestor => ancestor.IsFreeForm).Count() == ObjectMarkers.DeepestTree)
        {
            run.Error($"A data tree nests more than {ObjectMarkers.DeepestTree} deep", node);
        }
    }

    [GeneratedRegex(@"%%|%[-+0#]*\d*(\.\d+)?(ll|l|h)?[diuxXfgeEscSC]")]
    private static partial Regex PlaceholderPattern();
}
