using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class ShopTests
{
    private static readonly string[] Order = ["1", "2", "3", "4"];

    [Fact]
    public void A_row_that_is_not_offered_stays_in_the_table()
    {
        var document = Shop();
        document.Set(document.Find("Row", "2"), "offered", "0");

        var read = Reopen(document);

        Assert.Equal("0", read.Find("Row", "2").GetValue("offered"));
        Assert.Equal("1", read.Find("Row", "1").GetValue("offered"));
        Assert.Equal("Stock 1", NodeLabels.Label(read.Find("Row", "2").Parent!));
    }

    [Fact]
    public void Taking_a_stock_off_the_list_keeps_its_rows_and_offers_none()
    {
        var document = Shop();
        var stock = document.Find("Stock", "1");
        Assert.True(StructureEdits.IsListed(stock));

        document.Execute(StructureEdits.ToggleListed(stock)!);
        var read = Reopen(document);

        Assert.False(StructureEdits.IsListed(read.Find("Stock", "1")));
        Assert.All(read.Find("Stock", "1").Children, row => Assert.Equal(("0", "0"), (row.GetValue("offered"), row.GetValue("field38"))));

        read.Execute(StructureEdits.ToggleListed(read.Find("Stock", "1"))!);
        Assert.True(StructureEdits.IsListed(Reopen(read).Find("Stock", "1")));
    }

    [Fact]
    public void A_new_row_goes_after_the_others_in_the_index_and_the_others_keep_their_places()
    {
        var document = Shop();
        document.Execute(StructureEdits.Add(document.Find("Stock", "1"), document.First("Row").Element, out var added));

        var rows = Reopen(document).Root.DescendantsAndSelf().Where(node => node.Name == "Row").OrderBy(node => node.IndexOrder).Select(node => node.GetValue("id"));

        Assert.Equal([.. Order, added.GetValue("id")], rows);
    }

    [Fact]
    public void An_unlisted_stock_without_rows_is_warned_about_because_it_cannot_be_written()
    {
        var document = Shop();
        var stock = document.Root.Children[1].Children[0];
        document.Execute(new ReplaceChildrenCommand(stock, [], "Empty it"));

        Assert.Contains(document.Validate(), problem => problem.Node == stock && !problem.IsError);
        Assert.Empty(Reopen(document).Root.Children[1].Children);
    }

    // Stock 1 with rows 1 and 2 is listed, and stock 2 with rows 3 and 4 is not.
    private static DataSubDocument Shop()
    {
        var table = Samples.Table("data01.0m");
        var root = Samples.Full(table);
        foreach (var section in root.Children)
        {
            section.RemoveChild(section.Children[1]);
        }

        var number = 0;
        foreach (var node in root.DescendantsAndSelf().Where(node => node.Name == "Stock"))
        {
            node.FindField("id")!.Value = $"{++number}";
        }

        number = 0;
        foreach (var node in root.DescendantsAndSelf().Where(node => node.Name == "Row"))
        {
            node.FindField("id")!.Value = $"{++number}";
        }

        return Samples.Document(table, root);
    }

    private static DataSubDocument Reopen(DataSubDocument document) => DataSubDocument.Decode(document.Encode());
}
