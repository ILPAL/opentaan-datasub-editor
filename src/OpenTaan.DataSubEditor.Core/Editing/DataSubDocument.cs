using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Interop;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <param name="Path">The file that was written.</param>
/// <param name="BackupPath">Where the file that was there is kept, when this save made the backup.</param>
/// <param name="Size">The size of the file in bytes.</param>
public sealed record SaveResult(string Path, string? BackupPath, int Size);

/// <summary>
/// An opened table: its records, how its file wraps them, the undo history, and what it was when it was last saved.
/// </summary>
public sealed class DataSubDocument
{
    private ReferenceCatalog? _catalog;
    private int _catalogRevision = -1;

    private DataSubDocument(TableDef table, RecordNode root, DataSubWrapping wrapping, string? filePath, bool keepsRecords)
    {
        Table = table;
        Root = root;
        Wrapping = wrapping;
        FilePath = filePath is null ? null : Path.GetFullPath(filePath);
        KeepsRecords = keepsRecords;
        Original = Baseline = TreeSnapshot.Capture(root);
        History.Changed += (_, _) =>
        {
            Revision++;
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public TableDef Table { get; }

    public RecordNode Root { get; }

    /// <summary>How the file wraps its records, key included. Every save uses it again.</summary>
    public DataSubWrapping Wrapping { get; }

    public string? FilePath { get; }

    public string FileName => FilePath is null ? Table.FileName : Path.GetFileName(FilePath);

    /// <summary>
    /// Whether writing the table unedited gives exactly the records that were read. It does for the client's own
    /// files; one another tool wrote may number its objects in another way, which writing puts right.
    /// </summary>
    public bool KeepsRecords { get; }

    public UndoStack History { get; } = new();

    /// <summary>The table as it was opened.</summary>
    public TreeSnapshot Original { get; }

    /// <summary>The table as it was last saved.</summary>
    public TreeSnapshot Baseline { get; private set; }

    /// <summary>Grows with every edit.</summary>
    public int Revision { get; private set; }

    /// <summary>Raised after every edit, undo, redo and save.</summary>
    public event EventHandler? Changed;

    /// <summary>What other tables can name in this one.</summary>
    public ReferenceCatalog Catalog
    {
        get
        {
            if (_catalog is null || _catalogRevision != Revision)
            {
                _catalog = ReferenceCatalog.Of(Root);
                _catalogRevision = Revision;
            }

            return _catalog;
        }
    }

    // ---- Opening ----------------------------------------------------------------------------

    /// <exception cref="DataSubFormatException">The file is not one of the tables, or is damaged.</exception>
    public static DataSubDocument Open(string path) => Decode(File.ReadAllBytes(path), path);

    /// <summary>Reads a file. The table it holds is told by its records; its name only says which to try first.</summary>
    public static DataSubDocument Decode(byte[] file, string? path = null)
    {
        var records = DataSubContainer.Unwrap(file, out var wrapping);
        var named = path is null ? null : DataSubTables.ByFileName(Path.GetFileName(path));
        DataSubFormatException? problem = null;
        foreach (var table in DataSubTables.All.OrderByDescending(table => table == named))
        {
            try
            {
                var root = table.Codec.Decode(table, records);
                return new DataSubDocument(table, root, wrapping, path, table.Codec.Encode(root).AsSpan().SequenceEqual(records));
            }
            catch (DataSubFormatException ex)
            {
                // What is wrong with the table the name says is worth more than that the others do not fit.
                problem ??= named is null ? null : ex;
            }
        }

        throw problem ?? new DataSubFormatException("The file opens, but its records are not of any of the ten DataSub tables.");
    }

    /// <summary>A table read from XML, which has no file yet.</summary>
    public static DataSubDocument FromXml(byte[] xml)
    {
        var (table, root, wrapping) = XmlDocuments.Read(xml);
        return new DataSubDocument(table, root, wrapping, null, keepsRecords: true);
    }

    // ---- Editing ----------------------------------------------------------------------------

    public void Execute(IEditCommand command) => History.Execute(command);

    public IReadOnlyList<RecordChange> GetChanges() => ChangeTracker.Compare(Baseline, Root);

    /// <param name="catalog">What is known of the other tables, or null for this one alone.</param>
    public IReadOnlyList<ValidationProblem> Validate(ReferenceCatalog? catalog = null) => Validator.Validate(Table, Root, Original, catalog ?? Catalog);

    /// <summary>
    /// Takes over the table of an XML file in one step that can be undone. Records are matched by their ids, so only
    /// what differs shows as changed. The file keeps its own key.
    /// </summary>
    /// <exception cref="DataSubFormatException">The XML is not of this table.</exception>
    public void ImportXml(byte[] xml)
    {
        var (table, root, _) = XmlDocuments.Read(xml);
        if (table != Table)
        {
            throw new DataSubFormatException($"The XML holds {table}, and this is {Table}.");
        }

        Execute(new ReplaceChildrenCommand(Root, TreeMerge.Adopt(Root, root).SwapChildren([]), "Import XML"));
    }

    /// <summary>Goes back to the table as it was last saved, in one step that can be undone.</summary>
    public void DiscardChanges() =>
        Execute(new ReplaceChildrenCommand(Root, Baseline.Rebuild(Root.Id).SwapChildren([]), "Discard all changes"));

    // ---- Writing ----------------------------------------------------------------------------

    public byte[] ToXml() => XmlDocuments.Write(Table, Root, Wrapping);

    /// <summary>The file as the client reads it, after checking that it reads back as what was meant to be written.</summary>
    /// <exception cref="InvalidOperationException">The table has errors, or the check failed.</exception>
    public byte[] Encode()
    {
        if (Validate().FirstOrDefault(problem => problem.IsError) is { } error)
        {
            throw new InvalidOperationException($"{error.Message} ({error.Location}).");
        }

        var records = Table.Codec.Encode(Root);
        var file = DataSubContainer.Wrap(records, Wrapping);
        try
        {
            var read = DataSubContainer.Unwrap(file, out var wrapping);
            if (wrapping == Wrapping && read.AsSpan().SequenceEqual(records)
                && Table.Codec.Encode(Table.Codec.Decode(Table, read)).AsSpan().SequenceEqual(records))
            {
                return file;
            }
        }
        catch (DataSubFormatException ex)
        {
            throw new InvalidOperationException($"The new file does not read back, so nothing was written. {ex.Message}", ex);
        }

        throw new InvalidOperationException("The new file does not read back as the same table, so nothing was written.");
    }

    /// <summary>
    /// Saves over the opened file. The first version of the file is kept beside it as <c>.bak</c>, and a later save
    /// never replaces that backup.
    /// </summary>
    public SaveResult Save(bool createBackup = true)
    {
        var result = Write(FilePath ?? throw new InvalidOperationException("The table has no file to save to."), createBackup);
        Baseline = TreeSnapshot.Capture(Root);

        // Edits after a save start a new undo step, so that one Undo never goes past what was saved.
        History.BreakMerge();
        Changed?.Invoke(this, EventArgs.Empty);
        return result;
    }

    /// <summary>Writes the table to another file. The document stays that of its own file, with its unsaved changes.</summary>
    public SaveResult SaveCopy(string path, bool createBackup = true) => Write(path, createBackup);

    private SaveResult Write(string path, bool createBackup)
    {
        var file = Encode();
        return new SaveResult(Path.GetFullPath(path), SafeFile.Write(path, file, createBackup), file.Length);
    }
}
