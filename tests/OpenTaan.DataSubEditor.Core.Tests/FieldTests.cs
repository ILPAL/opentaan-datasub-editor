using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class FieldTests
{
    [Theory]
    [InlineData(0u)]
    [InlineData(0x80000000u)]
    [InlineData(0x3F800000u)]
    [InlineData(0x7F7FFFFFu)]
    [InlineData(0x00000001u)]
    [InlineData(0x7FC00000u)]
    [InlineData(0xFFC12345u)]
    [InlineData(0x7F800000u)]
    public void Every_fraction_keeps_its_bits(uint bits)
    {
        var field = new FieldDef("field00", FieldType.F32);

        Assert.True(field.TryParse(field.Format(bits), out var read));
        Assert.Equal(bits, read);
    }

    [Theory]
    [InlineData(FieldType.U8, "255", true)]
    [InlineData(FieldType.U8, "256", false)]
    [InlineData(FieldType.U8, "0xFF", true)]
    [InlineData(FieldType.U8, "0x100", false)]
    [InlineData(FieldType.U16, "65536", false)]
    [InlineData(FieldType.U32, "4294967295", true)]
    [InlineData(FieldType.U32, "-1", false)]
    [InlineData(FieldType.U32, "", false)]
    [InlineData(FieldType.U32, " 1", false)]
    [InlineData(FieldType.I32, "-2147483648", true)]
    [InlineData(FieldType.F32, "1.5", true)]
    [InlineData(FieldType.F32, "1,5", false)]
    [InlineData(FieldType.F32, "1e99", false)]
    [InlineData(FieldType.Text, "bất kỳ", true)]
    public void A_value_must_fit_its_field(FieldType type, string text, bool fits) =>
        Assert.Equal(fits, new FieldDef("field00", type).Check(text) is null);

    // Not a row of the theory above: an attribute cannot hold half of a pair.
    [Fact]
    public void Half_of_a_character_pair_is_no_text()
    {
        var field = new FieldDef("field00", FieldType.Text);

        Assert.NotNull(field.Check("a" + '\uD800'));
        Assert.NotNull(field.Check('\uDC00' + "a"));
        Assert.Null(field.Check("\uD83D\uDE00"));
    }
}
