using System.Text;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class TableTests
{
    [Theory]
    [MemberData(nameof(Samples.TableNames), MemberType = typeof(Samples))]
    public void A_table_with_every_kind_of_record_reads_back(string name)
    {
        var table = Samples.Table(name);
        var root = Samples.Full(table);

        var read = table.Codec.Decode(table, table.Codec.Encode(root));

        Assert.True(root.ContentEquals(read));
    }

    [Theory]
    [MemberData(nameof(Samples.TableNames), MemberType = typeof(Samples))]
    public void A_table_goes_through_XML_unchanged(string name)
    {
        var document = Samples.Document(Samples.Table(name));

        var read = DataSubDocument.FromXml(document.ToXml());

        Assert.Same(document.Table, read.Table);
        Assert.Equal(document.Wrapping, read.Wrapping);
        Assert.Equal(document.Records(), read.Records());
        Assert.Equal(document.ToXml(), read.ToXml());
    }

    [Theory]
    [MemberData(nameof(Samples.TableNames), MemberType = typeof(Samples))]
    public void Records_that_end_early_or_go_on_are_refused(string name)
    {
        var table = Samples.Table(name);
        var records = table.Codec.Encode(Samples.Full(table));

        Assert.Throws<DataSubFormatException>(() => table.Codec.Decode(table, [.. records, 0]));
        for (var length = 0; length < records.Length; length += Math.Max(1, records.Length / 200))
        {
            Assert.Throws<DataSubFormatException>(() => table.Codec.Decode(table, records[..length]));
        }
    }

    [Theory]
    [MemberData(nameof(Samples.TableNames), MemberType = typeof(Samples))]
    public void Damaged_records_never_do_anything_but_refuse(string name)
    {
        var table = Samples.Table(name);
        var records = table.Codec.Encode(Samples.Full(table));
        var random = new Random(20);
        for (var round = 0; round < 500; round++)
        {
            var damaged = records.ToArray();
            damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            try
            {
                table.Codec.Decode(table, damaged);
            }
            catch (DataSubFormatException)
            {
                // Refusing is right, and so is reading another value; anything else fails the test.
            }
        }
    }

    [Theory]
    [MemberData(nameof(Samples.TableNames), MemberType = typeof(Samples))]
    public void The_table_is_told_by_its_records_and_not_by_the_name_of_the_file(string name)
    {
        var table = Samples.Table(name);

        Assert.Same(table, Samples.Document(table, path: "copy.0m").Table);
        Assert.Same(table, Samples.Document(table, path: DataSubTables.All.First(other => other != table).FileName).Table);
    }

    [Fact]
    public void Every_field_that_is_not_understood_says_so()
    {
        foreach (var element in DataSubTables.All.SelectMany(table => Elements(table.Root)))
        {
            Assert.All(element.Columns.Where(field => field.IsUnknown), field =>
            {
                Assert.EndsWith("(unused)", field.Label);
                Assert.StartsWith("The client loads it but never uses it.", field.Hint);
            });
            Assert.All(element.Summary, name => Assert.NotNull(element.FindField(name)));
            Assert.True(element.IdField is null || element.FindField(element.IdField) is not null);
            Assert.True(element.TitleField is null || element.FindField(element.TitleField) is not null);
        }
    }

    [Theory]
    [InlineData("Fire", "field18")]
    [InlineData("Fire", "field24")]
    [InlineData("Effect", "param2")]
    public void The_weapon_numbers_the_client_reads_as_fractions_are_stored_as_fractions(string element, string name)
    {
        var field = Elements(Samples.Table("data05.0m").Root).First(candidate => candidate.Name == element).FindField(name)!;

        Assert.True(field.TryParse("1.5", out var bits));
        Assert.Equal(0x3FC00000u, bits);
        Assert.Equal("0", field.Format(0));
    }

    [Fact]
    public void An_object_two_records_share_stays_one_until_one_of_them_changes()
    {
        var table = Samples.Table("data00.0m");
        var root = Samples.Full(table);
        var items = root.Children[0].Children.Where(item => item.Children.Any(child => child.Name == "OptionGroup")).ToList();
        var group = items[0].Children.First(child => child.Name == "OptionGroup");
        items[1].InsertChild(0, group.CloneShared());
        var apart = items[2].Children.First(child => child.Name == "OptionGroup");
        Assert.NotSame(group, apart);
        var document = Samples.Document(table, root);

        var xml = Encoding.UTF8.GetString(document.ToXml());
        Assert.Single(xml.Split("<OptionGroupRef "), part => part.StartsWith("objectKey", StringComparison.Ordinal));
        Assert.Equal(document.Records(), DataSubDocument.FromXml(document.ToXml()).Records());

        var size = document.Records().Length;
        var shared = document.Root.Children[0].Children[1].Children[0];
        document.Set(shared.Children[0], "field04", "77.5");

        Assert.DoesNotContain("OptionGroupRef", Encoding.UTF8.GetString(document.ToXml()), StringComparison.Ordinal);
        Assert.True(document.Records().Length > size);
        Assert.NotEqual("77.5", document.Root.Children[0].Children[0].Children[0].Children[0].GetValue("field04"));
    }

    [Theory]
    [InlineData("<ShopTable compressed=\"true\" scrambleKey=\"0x1\"><Stocks><Stock id=\"1\"/></Stocks></ShopTable>")]
    [InlineData("<MapTable compressed=\"true\" scrambleKey=\"0x1\"/>")]
    [InlineData("<MapTable scrambleKey=\"0x1\"><Maps/></MapTable>")]
    [InlineData("<MapTable compressed=\"true\" scrambleKey=\"0x1\"><Maps extra=\"1\"/></MapTable>")]
    [InlineData("<Other compressed=\"true\" scrambleKey=\"0x1\"/>")]
    [InlineData("<!DOCTYPE a [<!ENTITY b \"c\">]><MapTable compressed=\"true\" scrambleKey=\"0x1\"><Maps/></MapTable>")]
    [InlineData("not xml")]
    public void XML_that_would_lose_something_is_refused(string xml) =>
        Assert.Throws<DataSubFormatException>(() => DataSubDocument.FromXml(Encoding.UTF8.GetBytes(xml)));

    private static IEnumerable<ElementDef> Elements(ElementDef root) => root.ChildParts.SelectMany(part => part.Elements).SelectMany(Elements).Prepend(root);
}
