using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class EditingTests
{
    [Theory]
    [MemberData(nameof(Samples.TableNames), MemberType = typeof(Samples))]
    public void Any_edits_can_be_saved_undone_redone_and_reverted_one_by_one(string name)
    {
        var document = Samples.Document(Samples.Table(name));
        var before = document.Records();
        var random = new Random(4);
        for (var round = 0; round < 120; round++)
        {
            EditSomething(document, random);
        }

        Assert.DoesNotContain(document.Validate(), problem => problem.IsError);
        var after = document.Records();
        Assert.Equal(after, DataSubDocument.Decode(document.Encode()).Records());

        Repeat(document.History.Undo);
        Assert.Equal(before, document.Records());
        Assert.Empty(document.GetChanges());

        Repeat(document.History.Redo);
        Assert.Equal(after, document.Records());

        while (document.GetChanges() is { Count: > 0 } changes)
        {
            document.Execute(changes[random.Next(changes.Count)].CreateRevertCommand());
        }

        Assert.Equal(before, document.Records());

        static void Repeat(Func<bool> step)
        {
            while (step())
            {
            }
        }
    }

    [Fact]
    public void Typing_in_one_field_is_one_step()
    {
        var document = Samples.Document(Samples.Table("data07.0m"));
        var map = document.First("Map");
        var before = map.GetValue("name");

        document.Set(map, "name", "R");
        document.Set(map, "name", "Rừng");
        document.Set(map, "resource", "forest");
        document.History.Undo();

        Assert.Equal("Rừng", map.GetValue("name"));
        document.History.Undo();
        Assert.Equal(before, map.GetValue("name"));
    }

    [Fact]
    public void A_change_that_is_taken_back_by_hand_is_no_change()
    {
        var document = Samples.Document(Samples.Table("data07.0m"));
        var map = document.First("Map");
        var before = map.GetValue("name")!;

        document.Set(map, "name", "x");
        var change = Assert.Single(document.GetChanges());
        Assert.Equal((ChangeKind.ValueChanged, before, "x"), (change.Kind, change.Before, change.After));

        document.Set(map, "name", before);
        Assert.Empty(document.GetChanges());
    }

    [Fact]
    public void Copies_and_new_records_get_ids_of_their_own()
    {
        var document = Samples.Document(Samples.Table("data00.0m"));
        var items = document.Root.Children[0];
        foreach (var kind in StructureEdits.Addable(items))
        {
            document.Execute(StructureEdits.Add(items, kind, out _));
        }

        document.Execute(StructureEdits.Duplicate(items.Children[0], out var copy));

        Assert.Equal(1, copy.IndexInParent);
        Assert.Equal(items.Children.Count, items.Children.Select(item => item.GetValue("id")).Distinct().Count());
        Assert.DoesNotContain(document.Validate(), problem => problem.IsError);
    }

    [Fact]
    public void A_copied_card_keeps_the_ids_that_only_count_within_it()
    {
        var document = Samples.Document(Samples.Table("data09.0m"));
        var card = document.First("Card");

        document.Execute(StructureEdits.Duplicate(card, out var copy));

        Assert.NotEqual(card.GetValue("id"), copy.GetValue("id"));
        Assert.Equal(card.Children[0].Children.Select(item => item.GetValue("id")), copy.Children[0].Children.Select(item => item.GetValue("id")));
        Assert.DoesNotContain(document.Validate(), problem => problem.IsError);
    }

    [Fact]
    public void Replacing_whole_values_leaves_longer_ones_alone()
    {
        var document = Samples.Document(Samples.Table("data06.0m"));
        var drops = document.Root.Children[1].Children;
        document.Set(drops[0], "maxQuality", "10");
        document.Set(drops[1], "maxQuality", "100");

        document.Execute(TreeSearch.CreateReplaceAllCommand(drops, "10", "20", wholeValue: true)!);

        Assert.Equal(("20", "100"), (drops[0].GetValue("maxQuality"), drops[1].GetValue("maxQuality")));
    }

    [Fact]
    public void Importing_XML_shows_only_what_differs()
    {
        var document = Samples.Document(Samples.Table("data01.0m"));
        var edited = DataSubDocument.FromXml(document.ToXml());
        var row = edited.First("Row");
        edited.Set(row, "price", "4321");
        edited.Execute(new RemoveNodeCommand(edited.Root.DescendantsAndSelf().Last(node => node.Name == "Row")));
        edited.Execute(StructureEdits.ToggleListed(edited.First("Stock"))!);

        document.ImportXml(edited.ToXml());

        Assert.Equal(edited.Records(), document.Records());
        var kinds = document.GetChanges().Select(change => change.Kind).ToList();
        Assert.Single(kinds, ChangeKind.Moved);
        Assert.Single(kinds, ChangeKind.Removed);
        Assert.DoesNotContain(ChangeKind.Added, kinds);
        Assert.Contains(document.GetChanges(), change => change.Field?.Key == "price" && change.After == "4321");

        document.History.Undo();
        Assert.Empty(document.GetChanges());
    }

    [Fact]
    public void XML_of_another_table_is_not_imported()
    {
        var document = Samples.Document(Samples.Table("data01.0m"));

        Assert.Throws<DataSubFormatException>(() => document.ImportXml(Samples.Document(Samples.Table("data07.0m")).ToXml()));
        Assert.Empty(document.GetChanges());
    }

    [Fact]
    public void Discarding_goes_back_to_what_was_saved_and_can_be_undone()
    {
        var document = Samples.Document(Samples.Table("data05.0m"));
        var before = document.Records();
        document.Execute(new RemoveNodeCommand(document.First("Weapon")));
        var after = document.Records();

        document.DiscardChanges();
        Assert.Equal(before, document.Records());
        Assert.Empty(document.GetChanges());

        document.History.Undo();
        Assert.Equal(after, document.Records());
    }

    private static void EditSomething(DataSubDocument document, Random random)
    {
        var nodes = document.Root.DescendantsAndSelf().ToList();
        var node = nodes[random.Next(nodes.Count)];
        switch (random.Next(6))
        {
            case 0 when StructureEdits.Addable(node) is { Count: > 0 } kinds:
                document.Execute(StructureEdits.Add(node, kinds[random.Next(kinds.Count)], out _));
                break;
            case 1 when StructureEdits.CanDelete(node):
                document.Execute(new RemoveNodeCommand(node));
                break;
            case 2 when StructureEdits.CanDuplicate(node):
                document.Execute(StructureEdits.Duplicate(node, out _));
                break;
            case 3 when StructureEdits.Shift(node, (random.Next(2) * 2) - 1) is { } move:
                document.Execute(move);
                break;
            case 4 when StructureEdits.ToggleListed(node) is { } toggle:
                document.Execute(toggle);
                break;
            default:
                var fields = node.Fields.Where(field => field.Definition is not { } definition
                    || (definition.Name != node.Element!.IdField && definition != node.Element.MapKey)).ToList();
                if (fields.Count > 0)
                {
                    var field = fields[random.Next(fields.Count)];
                    var number = (uint)random.Next(100);
                    document.Execute(SetTextCommand.Value(field, field.Definition is { IsText: false } definition ? definition.Format(number) : $"Sửa {number}"));
                }

                break;
        }
    }
}
