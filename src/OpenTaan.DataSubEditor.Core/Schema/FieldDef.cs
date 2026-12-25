using System.Globalization;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Schema;

public enum FieldType
{
    U8,
    U16,
    U32,
    I32,
    F32,
    Text,
}

/// <summary>What the number in a field names.</summary>
public enum RefKind
{
    None,
    Item,
    Color,
    BingoCard,
    GameItem,
    OptionType,
}

/// <summary>A value with a known meaning.</summary>
public sealed record Choice(string Value, string Meaning);

/// <summary>A field of a record: how it is stored, and how it is shown, checked and explained.</summary>
public sealed class FieldDef
{
    private const string HexPrefix = "0x";

    public FieldDef(string name, FieldType type, string? label = null, string? hint = null)
    {
        Name = name;
        Type = type;
        IsUnknown = label is null;
        Label = label ?? $"Field {name["field".Length..]} (unused)";
        Hint = hint ?? (IsUnknown ? "The client loads it but never uses it. The number is where it keeps it in the record." : null);
        Default = type == FieldType.Text ? string.Empty : "0";
    }

    /// <summary>The name in XML. Many are named by the offset in the client's record, as the OpenTaan server does, and keep that name so that its files still load.</summary>
    public string Name { get; }

    public FieldType Type { get; }

    public string Label { get; }

    public string? Hint { get; }

    /// <summary>Nothing tells what the field is for: the client loads and saves it and never uses it.</summary>
    public bool IsUnknown { get; }

    /// <summary>The value of a new record.</summary>
    public string Default { get; init; }

    /// <summary>The values whose meaning is known. Others are allowed.</summary>
    public IReadOnlyList<Choice> Choices { get; init; } = [];

    public RefKind Reference { get; init; }

    /// <summary>When the field names what <see cref="Reference"/> says; null for always.</summary>
    public Func<RecordNode, bool>? ReferenceWhen { get; init; }

    /// <summary>Written in hexadecimal.</summary>
    public bool IsHex { get; init; }

    /// <summary>A number with a fraction that XML holds as the bits of it, as the OpenTaan server writes it.</summary>
    public bool BitsInXml { get; init; }

    /// <summary>A text the client fills in, so its <c>%d</c> and <c>%s</c> must stay as they are.</summary>
    public bool IsFormat { get; init; }

    /// <summary>A text that can have several lines.</summary>
    public bool IsMultiline { get; init; }

    public bool IsText => Type == FieldType.Text;

    // ---- Text and value ---------------------------------------------------------------------

    /// <summary>Why <paramref name="text"/> is no value of this field, or null when it is one.</summary>
    public string? Check(string text)
    {
        if (IsText)
        {
            return IsValidText(text) ? null : $"{Label} holds half of a character pair, which is not valid text";
        }

        return TryParse(text, out _) ? null : Type switch
        {
            FieldType.F32 => $"{Label} must be a number like 1.5 (with a dot)",
            FieldType.I32 => $"{Label} must be a whole number from {int.MinValue} to {int.MaxValue}",
            _ => $"{Label} must be a whole number from 0 to {Maximum}",
        };
    }

    /// <summary>The largest whole number an unsigned field holds.</summary>
    public uint Maximum => Type switch
    {
        FieldType.U8 => byte.MaxValue,
        FieldType.U16 => ushort.MaxValue,
        _ => uint.MaxValue,
    };

    /// <summary>The bits of the number <paramref name="text"/> says, in the low end of <paramref name="bits"/>.</summary>
    public bool TryParse(string text, out uint bits)
    {
        bits = 0;
        if (text.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return uint.TryParse(text.AsSpan(HexPrefix.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bits)
                && (Type is FieldType.F32 or FieldType.I32 || bits <= Maximum);
        }

        switch (Type)
        {
            case FieldType.F32:
                if (!float.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var number)
                    || !float.IsFinite(number))
                {
                    return false;
                }

                bits = BitConverter.SingleToUInt32Bits(number);
                return true;
            case FieldType.I32:
                var signed = int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value);
                bits = unchecked((uint)value);
                return signed;
            case FieldType.Text:
                return false;
            default:
                return uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out bits) && bits <= Maximum;
        }
    }

    /// <summary>The text of a value read from the records. Parsing it gives the same bits.</summary>
    public string Format(uint bits)
    {
        if (Type == FieldType.F32)
        {
            var text = BitConverter.UInt32BitsToSingle(bits).ToString("R", CultureInfo.InvariantCulture);
            return TryParse(text, out var same) && same == bits ? text : $"{HexPrefix}{bits:X8}";
        }

        return IsHex ? $"{HexPrefix}{bits:X8}"
            : Type == FieldType.I32 ? unchecked((int)bits).ToString(CultureInfo.InvariantCulture)
            : bits.ToString(CultureInfo.InvariantCulture);
    }

    internal string Read(RecordReader reader) => Type switch
    {
        FieldType.Text => reader.ReadText(),
        FieldType.U8 => Format(reader.ReadByte()),
        FieldType.U16 => Format(reader.ReadUInt16()),
        _ => Format(reader.ReadUInt32()),
    };

    internal void Write(RecordWriter writer, string text)
    {
        if (IsText)
        {
            writer.WriteText(text);
            return;
        }

        if (!TryParse(text, out var bits))
        {
            throw new InvalidOperationException(Check(text));
        }

        switch (Type)
        {
            case FieldType.U8:
                writer.WriteByte((byte)bits);
                break;
            case FieldType.U16:
                writer.WriteUInt16((ushort)bits);
                break;
            default:
                writer.WriteUInt32(bits);
                break;
        }
    }

    /// <summary>What a value means, when it is one of <see cref="Choices"/>.</summary>
    public string? MeaningOf(string value)
    {
        foreach (var choice in Choices)
        {
            if (choice.Value == value)
            {
                return choice.Meaning;
            }
        }

        return null;
    }

    public override string ToString() => $"{Name}: {Type}";

    private static bool IsValidText(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (!char.IsSurrogate(text[i]))
            {
                continue;
            }

            if (i + 1 >= text.Length || !char.IsSurrogatePair(text[i], text[i + 1]))
            {
                return false;
            }

            i++;
        }

        return true;
    }
}
