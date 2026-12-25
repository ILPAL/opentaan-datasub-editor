using OpenTaan.DataSubEditor.Core.Format;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class ContainerTests
{
    private static readonly byte[] Records = [.. Enumerable.Range(0, 300).Select(number => (byte)(number * 7))];

    [Theory]
    [InlineData(true, 0xA3B473C3)]
    [InlineData(true, 0u)]
    [InlineData(false, 0x12345678)]
    public void Unwrapping_gives_the_records_and_how_they_were_wrapped(bool compressed, uint key)
    {
        var wrapping = new DataSubWrapping(compressed, key);

        var records = DataSubContainer.Unwrap(DataSubContainer.Wrap(Records, wrapping), out var read);

        Assert.Equal(Records, records);
        Assert.Equal(wrapping, read);
    }

    [Fact]
    public void A_file_starts_with_its_size_its_mark_its_flags_and_the_sum_of_its_records()
    {
        var file = DataSubContainer.Wrap([1, 2, 3], new DataSubWrapping(Compressed: false, 0x12345678));

        // Sum of 1, 2, 3 from zero: 6 in the low half, and 1 + 3 + 6 in the high one. The key stream starts at the
        // key xor 0x8473FBC1, whose low bytes are B9, AD and 47.
        Assert.Equal<byte>(
            [13, 0, 0, 0, (byte)'S', 2, 6, 0, 10, 0, 0x78, 0x56, 0x34, 0x12, 1 ^ 0xB9, 2 ^ 0xAD, 3 ^ 0x47],
            file);
    }

    [Fact]
    public void A_damaged_file_is_refused()
    {
        var file = DataSubContainer.Wrap(Records, new DataSubWrapping(Compressed: false, 5));
        file[40] ^= 1;

        Assert.Throws<DataSubFormatException>(() => DataSubContainer.Unwrap(file, out _));
    }

    [Fact]
    public void Every_shortened_file_is_refused()
    {
        var file = DataSubContainer.Wrap(Records, DataSubWrapping.Stock);

        for (var length = 0; length < file.Length; length++)
        {
            Assert.Throws<DataSubFormatException>(() => DataSubContainer.Unwrap(file[..length], out _));
        }
    }

    [Theory]
    [InlineData("ItemDef", 0x0A60029Eu)]
    [InlineData("StockDef", 0x0DF50313u)]
    public void A_class_is_known_by_the_sum_of_its_name(string name, uint id) => Assert.Equal(id, ZeroStartAdler32.OfClassName(name));
}
