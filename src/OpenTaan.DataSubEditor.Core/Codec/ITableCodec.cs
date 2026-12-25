using System.Xml.Linq;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Codec;

/// <summary>Turns a table's records, and its XML, into the tree the editor shows, and back.</summary>
internal interface ITableCodec
{
    /// <exception cref="Format.DataSubFormatException">The records are not of this table.</exception>
    RecordNode Decode(TableDef table, byte[] records);

    /// <exception cref="InvalidOperationException">The tree holds something the records cannot.</exception>
    byte[] Encode(RecordNode root);

    /// <summary>The sections of the XML, without the root element that says how the file is wrapped.</summary>
    IEnumerable<XElement> ToXml(RecordNode root);

    /// <exception cref="Format.DataSubFormatException">The XML is not of this table.</exception>
    RecordNode FromXml(TableDef table, XElement root);
}
