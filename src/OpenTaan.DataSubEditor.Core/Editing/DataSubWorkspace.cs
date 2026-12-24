using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Schema;
using OpenTaan.DataSubEditor.Core.Validation;

namespace OpenTaan.DataSubEditor.Core.Editing;

/// <summary>A file of an opened folder: the table it holds, or why it could not be opened.</summary>
public sealed record WorkspaceFile(string Path, DataSubDocument? Document, string? Problem)
{
    public string FileName => System.IO.Path.GetFileName(Path);
}

/// <summary>
/// The tables of one <c>DataSub</c> folder, opened together: a table names records of others, such as the item a shop
/// row sells.
/// </summary>
public sealed class DataSubWorkspace
{
    private DataSubWorkspace(string folder, IReadOnlyList<WorkspaceFile> files)
    {
        Folder = folder;
        Files = files;
    }

    public string Folder { get; }

    /// <summary>The client's own ten first, in their order, and then any other table in the folder.</summary>
    public IReadOnlyList<WorkspaceFile> Files { get; }

    /// <summary>
    /// Opens every table of a folder. A file with the name of a table that cannot be opened is listed with the reason;
    /// any other <c>.0m</c> file that is not a table is left out, unless it is <paramref name="wanted"/>.
    /// </summary>
    public static DataSubWorkspace Open(string folder, string? wanted = null)
    {
        folder = Path.GetFullPath(folder);
        wanted = wanted is null ? null : Path.GetFullPath(wanted);
        var files = new List<WorkspaceFile>();
        foreach (var path in Directory.EnumerateFiles(folder)
            .Where(path => path.EndsWith(".0m", StringComparison.OrdinalIgnoreCase) || path == wanted)
            .OrderBy(path => DataSubTables.ByFileName(Path.GetFileName(path)) is null)
            .ThenBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                files.Add(new WorkspaceFile(path, DataSubDocument.Open(path), null));
            }
            catch (Exception ex) when (ex is DataSubFormatException or IOException or UnauthorizedAccessException)
            {
                if (path == wanted || DataSubTables.ByFileName(Path.GetFileName(path)) is not null)
                {
                    files.Add(new WorkspaceFile(path, null, ex.Message));
                }
            }
        }

        return new DataSubWorkspace(folder, files);
    }

    /// <summary>What a table can name: its own records first, and those of the others.</summary>
    public ReferenceCatalog CatalogFor(DataSubDocument document) => ReferenceCatalog.Merge(
        Files.Select(file => file.Document).OfType<DataSubDocument>().Where(other => other != document).Prepend(document).Select(other => other.Catalog));
}
