using System.Xml;
using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>Fields as XML attributes, named and written as the OpenTaan server's <c>convert</c> command does.</summary>
internal static class XmlFields
{
    public const string ObjectKey = "objectKey";
    public const string TreeKey = "treeKey";

    public static XAttribute Write(RecordField field)
    {
        var value = field.Value;
        if (field.Definition is { IsText: false } definition && definition.TryParse(value, out var bits))
        {
            value = definition.BitsInXml ? bits.ToString(System.Globalization.CultureInfo.InvariantCulture) : definition.Format(bits);
        }

        return new XAttribute(field.Key, value);
    }

    public static RecordField? ReadOptional(XElement element, FieldDef field)
    {
        if (element.Attribute(field.Name)?.Value is not { } text)
        {
            return null;
        }

        if (field.IsText)
        {
            return new RecordField(field, text);
        }

        // A number written as its bits is a whole number, whatever the field's own type.
        var parser = field.BitsInXml ? Bits : field;
        return parser.TryParse(text, out var bits)
            ? new RecordField(field, field.Format(bits))
            : throw Refusal(element, $"{element.Name}'s {field.Name} is \"{text}\", which is not a value it can hold");
    }

    public static RecordField Read(XElement element, FieldDef field) =>
        ReadOptional(element, field) ?? throw Refusal(element, $"{element.Name} has no {field.Name}");

    /// <summary>The key an element gives its object or tree, or null when it leaves it to the object's place.</summary>
    public static ushort? ReadKey(XElement element, string name) =>
        element.Attribute(name)?.Value is not { } text ? null
        : ushort.TryParse(text, out var key) ? key
        : throw Refusal(element, $"{element.Name}'s {name} is \"{text}\", which is not a key");

    /// <summary>Refuses an attribute that is none of <paramref name="names"/>, which would otherwise be lost.</summary>
    public static void NoOthers(XElement element, IEnumerable<string> names)
    {
        var known = names.ToHashSet(StringComparer.Ordinal);
        if (element.Attributes().FirstOrDefault(attribute => !known.Contains(attribute.Name.ToString())) is { } extra)
        {
            throw Refusal(element, $"{element.Name} has {extra.Name}, which it does not take");
        }
    }

    /// <summary>The elements in <paramref name="parent"/>, which may hold nothing but those named.</summary>
    public static List<XElement> Children(XElement parent, params string[] names)
    {
        var children = new List<XElement>();
        foreach (var node in parent.Nodes())
        {
            if (node is not XElement child)
            {
                throw Refusal(parent, $"{parent.Name} holds text, where it holds only elements");
            }

            if (!names.Contains(child.Name.ToString()))
            {
                throw Refusal(child, names.Length == 0
                    ? $"{parent.Name} holds {child.Name}, where it holds nothing"
                    : $"{parent.Name} holds {child.Name}, where it holds only {string.Join(" or ", names)}");
            }

            children.Add(child);
        }

        return children;
    }

    public static DataSubFormatException Refusal(XElement element, string problem) =>
        new(((IXmlLineInfo)element).HasLineInfo() ? $"Line {((IXmlLineInfo)element).LineNumber}: {problem}." : $"{problem}.");

    private static FieldDef Bits { get; } = new("field", FieldType.U32);
}
