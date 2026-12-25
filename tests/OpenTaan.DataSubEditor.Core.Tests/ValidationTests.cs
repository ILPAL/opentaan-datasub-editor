using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class ValidationTests
{
    [Fact]
    public void A_value_that_does_not_fit_is_an_error_and_stops_the_save()
    {
        var document = Samples.Document(Samples.Table("data07.0m"));
        document.Set(document.First("Map"), "type", "256");

        var problem = Assert.Single(document.Validate(), problem => problem.IsError);

        Assert.Equal("type", problem.Field?.Key);
        Assert.Throws<InvalidOperationException>(document.Encode);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("0x1")]
    public void An_id_used_twice_is_an_error_however_it_is_written(string id)
    {
        var document = Samples.Document(Samples.Table("data07.0m"));
        var maps = document.Root.Children[0].Children;
        document.Set(maps[0], "id", "1");
        document.Set(maps[1], "id", id);

        Assert.Contains(document.Validate(), problem => problem.IsError && problem.Node == maps[1]);
    }

    [Fact]
    public void Items_of_different_kinds_share_their_ids()
    {
        var document = Samples.Document(Samples.Table("data00.0m"));
        var items = document.Root.Children[0].Children;
        var (first, other) = (items[0], items.First(item => item.Element != items[0].Element));
        document.Set(other, "id", first.GetValue("id")!);

        Assert.Contains(document.Validate(), problem => problem.IsError && problem.Node == other);
    }

    [Fact]
    public void An_id_that_names_nothing_is_a_warning_when_its_table_is_known()
    {
        var items = Samples.Document(Samples.Table("data00.0m"));
        var shop = Samples.Document(Samples.Table("data01.0m"));
        var row = shop.First("Row");
        shop.Set(row, "firstItemId", "987654");
        bool Warns(ReferenceCatalog catalog) => shop.Validate(catalog).Any(problem => problem is { IsError: false, Field.Key: "firstItemId" } && problem.Node == row);

        Assert.False(Warns(shop.Catalog));
        Assert.True(Warns(ReferenceCatalog.Merge([shop.Catalog, items.Catalog])));

        shop.Set(row, "firstItemId", items.First("ItemDefPart").GetValue("id")!);
        Assert.False(Warns(ReferenceCatalog.Merge([shop.Catalog, items.Catalog])));

        shop.Set(row, "firstItemId", "0");
        Assert.False(Warns(ReferenceCatalog.Merge([shop.Catalog, items.Catalog])));
    }

    [Theory]
    [InlineData("%d trận, %s", "%d %s", false)]
    [InlineData("%d trận, %s", "%s %d", true)]
    [InlineData("%d trận", "trận", true)]
    [InlineData("%2.2d:%2.2d", "%2.2d:%d", true)]
    [InlineData("50%%", "một nửa", false)]
    [InlineData("một nửa", "50% là", false)]
    public void Changing_what_the_client_fills_in_is_a_warning(string before, string after, bool warns)
    {
        var table = Samples.Table("data02.0m");
        var root = Samples.Full(table);
        root.Children[0].Children[0].FindField("value")!.Value = before;
        var document = Samples.Document(table, root);

        document.Set(document.First("String"), "value", after);

        Assert.Equal(warns, document.Validate().Any(problem => problem.Message.StartsWith("The client fills in", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("3", false)]
    [InlineData("4", true)]
    [InlineData("0xFF", true)]
    public void A_weapon_category_the_client_has_no_list_for_is_an_error_and_stops_the_save(string category, bool isError)
    {
        var document = Samples.Document(Samples.Table("data05.0m"));
        var weapon = document.First("Weapon");
        document.Set(weapon, "category", category);

        Assert.Equal(isError, document.Validate().Any(problem => problem.IsError && problem.Node == weapon && problem.Field?.Key == "category"));
        if (isError)
        {
            Assert.Throws<InvalidOperationException>(document.Encode);
        }
        else
        {
            document.Encode();
        }
    }

    [Fact]
    public void A_bingo_card_is_checked_against_its_grid_and_its_materials()
    {
        var document = Samples.Document(Samples.Table("data09.0m"));
        var card = document.First("Card");
        document.Set(card, "gridSize", "3");
        document.Set(card.Children[1].Children[0], "objectiveId", "999");

        var messages = document.Validate().Select(problem => problem.Message).ToList();

        Assert.Contains("A grid of 3 has 9 cells, and the card has 2", messages);
        Assert.Contains("The card has no material 999", messages);
    }

    [Fact]
    public void Ids_within_a_card_may_repeat_in_another()
    {
        var document = Samples.Document(Samples.Table("data09.0m"));
        var cards = document.Root.Children[0].Children;

        Assert.Equal(cards[0].Children[0].Children[0].GetValue("id"), cards[1].Children[0].Children[0].GetValue("id"));
        Assert.DoesNotContain(document.Validate(), problem => problem.IsError);

        document.Set(cards[0].Children[0].Children[1], "id", cards[0].Children[0].Children[0].GetValue("id")!);
        Assert.Contains(document.Validate(), problem => problem.IsError);
    }

    [Fact]
    public void A_data_tree_with_an_element_without_a_name_is_an_error()
    {
        var document = Samples.Document(Samples.Table("data00.0m"));
        var free = document.Root.DescendantsAndSelf().First(node => node.IsFreeForm);

        document.Execute(SetTextCommand.Name(free, " "));

        Assert.Contains(document.Validate(), problem => problem.IsError && problem.Node == free);
    }
}
