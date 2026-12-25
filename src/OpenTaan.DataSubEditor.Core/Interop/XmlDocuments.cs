using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Codec;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Interop;

/// <summary>
/// A table as XML that converts back to the client's own file. For the items, shop, game item and bingo tables it is
/// the same XML the OpenTaan server's <c>convert</c> command writes and reads.
/// </summary>
public static class XmlDocuments
{
    private const string CompressedName = "compressed";
    private const string KeyName = "scrambleKey";

    private static readonly XmlWriterSettings WriterSettings = new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Replace,
    };

    private static readonly XmlReaderSettings ReaderSettings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        IgnoreWhitespace = true,
    };

    /// <exception cref="InvalidOperationException">The table holds something XML cannot.</exception>
    public static byte[] Write(TableDef table, RecordNode root, DataSubWrapping wrapping)
    {
        try
        {
            var element = new XElement(
                table.Root.Name,
                new XAttribute(CompressedName, wrapping.Compressed),
                new XAttribute(KeyName, $"0x{wrapping.ScrambleKey:X8}"),
                table.Codec.ToXml(root));
            using var stream = new MemoryStream();
            using (var writer = XmlWriter.Create(stream, WriterSettings))
            {
                new XDocument(new XComment(Explanation(table)), element).Save(writer);
            }

            return stream.ToArray();
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException($"The table holds a character XML cannot: {ex.Message}", ex);
        }
    }

    /// <exception cref="DataSubFormatException">The XML is not of one of the tables.</exception>
    public static (TableDef Table, RecordNode Root, DataSubWrapping Wrapping) Read(byte[] xml)
    {
        XElement root;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml, writable: false), ReaderSettings);
            root = XDocument.Load(reader, LoadOptions.SetLineInfo).Root!;
        }
        catch (XmlException ex)
        {
            throw new DataSubFormatException($"This is not well-formed XML: {ex.Message}", ex);
        }

        var table = DataSubTables.ByXmlRoot(root.Name.ToString())
            ?? throw XmlFields.Refusal(root, $"the root is {root.Name}, which is none of {string.Join(", ", DataSubTables.All.Select(known => known.Root.Name))}");
        XmlFields.NoOthers(root, [CompressedName, KeyName]);
        var compressed = root.Attribute(CompressedName)?.Value switch
        {
            "true" => true,
            "false" => false,
            _ => throw XmlFields.Refusal(root, $"{root.Name} must say {CompressedName}=\"true\" or \"false\""),
        };
        var keyText = root.Attribute(KeyName)?.Value ?? string.Empty;
        var isHex = keyText.StartsWith("0x", StringComparison.Ordinal);
        if (!uint.TryParse(isHex ? keyText[2..] : keyText, isHex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out var key))
        {
            throw XmlFields.Refusal(root, $"{root.Name} must say its {KeyName}, such as 0xA3B473C3");
        }

        return (table, table.Codec.FromXml(table, root), new DataSubWrapping(compressed, key));
    }

    private static string Explanation(TableDef table) =>
        $" {table.Title}: {table.Description} Every field of every record is here, so it converts back to the client's {table.FileName}."
        + " A field named by an offset keeps that name so that older files still load; the editor says what it means. ";
}
