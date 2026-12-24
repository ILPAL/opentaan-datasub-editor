namespace OpenTaan.DataSubEditor.Core.Format;

/// <summary>
/// The client's checksum: Adler-32 with both sums starting from 0 (the standard one starts the first from 1).
/// It covers a file's records, and it also turns a class name into the id that names the class in the records.
/// </summary>
public static class ZeroStartAdler32
{
    private const uint Modulus = 65521;

    // The most bytes that can be summed before the 32-bit sums could overflow.
    private const int BlockSize = 5552;

    public static uint Of(ReadOnlySpan<byte> bytes)
    {
        uint sum = 0;
        uint sumOfSums = 0;
        while (!bytes.IsEmpty)
        {
            var block = bytes[..Math.Min(BlockSize, bytes.Length)];
            foreach (var value in block)
            {
                sum += value;
                sumOfSums += sum;
            }

            sum %= Modulus;
            sumOfSums %= Modulus;
            bytes = bytes[block.Length..];
        }

        return (sumOfSums << 16) | sum;
    }

    /// <summary>The id of a client class, such as <c>ItemDef</c>.</summary>
    public static uint OfClassName(string name) => Of(System.Text.Encoding.ASCII.GetBytes(name));
}
