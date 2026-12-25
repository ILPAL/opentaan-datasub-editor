namespace OpenTaan.DataSubEditor.Core.Schema.Tables;

/// <summary>Short names for the fields of the schemas. A field without a label is one whose meaning nothing in the client tells.</summary>
internal static class FieldFactory
{
    /// <summary>The hint of a field that nothing in the client reads but the code that loads and saves the table.</summary>
    public const string Unused = "The client loads it but never uses it.";

    public static readonly IReadOnlyList<Choice> YesNo = [new("0", "No"), new("1", "Yes")];

    public static readonly IReadOnlyList<Choice> Genders = [new("0", "Everyone"), new("1", "Men"), new("2", "Women")];

    public static FieldPart U8(string name, string? label = null, string? hint = null, string initial = "0", IReadOnlyList<Choice>? choices = null) =>
        Of(name, FieldType.U8, label, hint, initial, choices);

    public static FieldPart U16(string name, string? label = null, string? hint = null, string initial = "0", IReadOnlyList<Choice>? choices = null) =>
        Of(name, FieldType.U16, label, hint, initial, choices);

    public static FieldPart U32(string name, string? label = null, string? hint = null, string initial = "0") =>
        Of(name, FieldType.U32, label, hint, initial, null);

    public static FieldPart I32(string name, string? label = null, string? hint = null, string initial = "0") =>
        Of(name, FieldType.I32, label, hint, initial, null);

    public static FieldPart F32(string name, string? label = null, string? hint = null, string initial = "0") =>
        Of(name, FieldType.F32, label, hint, initial, null);

    public static FieldPart Text(string name, string? label = null, string? hint = null) =>
        Of(name, FieldType.Text, label, hint, string.Empty, null);

    public static FieldPart LongText(string name, string label, string? hint = null) =>
        new(new FieldDef(name, FieldType.Text, label, hint) { IsMultiline = true });

    /// <summary>A field that holds the id of something in this table or another.</summary>
    public static FieldPart Ref(string name, FieldType type, RefKind kind, string label, string? hint = null) =>
        new(new FieldDef(name, type, label, hint) { Reference = kind });

    public static FieldDef Key(FieldType type, string hint) => new("key", type, "Key", hint);

    private static FieldPart Of(string name, FieldType type, string? label, string? hint, string initial, IReadOnlyList<Choice>? choices) =>
        new(new FieldDef(name, type, label, hint) { Default = initial, Choices = choices ?? [] });
}
