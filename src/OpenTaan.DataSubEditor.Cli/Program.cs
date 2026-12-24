using System.Text;
using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Schema;

const string Usage = """
    opentaan-datasub: reads, checks and converts the client's DataSub tables.

      info <file or folder>                 what each table is, and how its file wraps it
      validate <file or folder>             checks the tables; the exit code is 1 when one has an error
      export <file.0m> <out.xml>            writes a table as XML
      import <file.xml> <out.0m>            writes a table back as the client reads it

    export and import do not replace a file unless --force is given. A replaced .0m keeps its first version as .bak.
    """;

Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
var force = args.Contains("--force");
var words = args.Where(argument => argument != "--force").ToArray();
try
{
    return words switch
    {
        ["info", var path] => Info(path),
        ["validate", var path] => Validate(path),
        ["export", var source, var target] => Export(source, target),
        ["import", var source, var target] => Import(source, target),
        [] or ["help"] or ["--help"] or ["-h"] => Say(Usage, 0),
        _ => Say(Usage, 2),
    };
}
catch (Exception ex) when (ex is DataSubFormatException or InvalidOperationException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static int Say(string text, int code)
{
    (code == 0 ? Console.Out : Console.Error).WriteLine(text);
    return code;
}

// The folder of a file is opened with it, so that what the table names in the others can be checked.
static (DataSubWorkspace Workspace, IReadOnlyList<WorkspaceFile> Wanted) Open(string path)
{
    if (Directory.Exists(path))
    {
        var workspace = DataSubWorkspace.Open(path);
        return workspace.Files.Count == 0
            ? throw new FileNotFoundException($"{path} holds no DataSub tables.")
            : (workspace, workspace.Files);
    }

    var file = Path.GetFullPath(path);
    if (!File.Exists(file))
    {
        throw new FileNotFoundException($"{path} does not exist.");
    }

    var around = DataSubWorkspace.Open(Path.GetDirectoryName(file)!, file);
    return (around, [.. around.Files.Where(known => known.Path == file)]);
}

static int Info(string path)
{
    var (_, files) = Open(path);
    foreach (var file in files)
    {
        if (file.Document is not { } document)
        {
            Console.WriteLine($"{file.FileName}: {file.Problem}");
            continue;
        }

        var records = string.Join(", ", document.Root.Children.Select(section => $"{section.Children.Count} in {section.Name}"));
        var wrapping = document.Wrapping;
        Console.WriteLine($"{file.FileName}: {document.Table.Title} · {records} · {(wrapping.Compressed ? "zlib" : "not compressed")} · key 0x{wrapping.ScrambleKey:X8}"
            + (document.KeepsRecords ? string.Empty : " · numbers its objects in another way than the client's files"));
    }

    return files.Any(file => file.Document is null) ? 1 : 0;
}

static int Validate(string path)
{
    var (workspace, files) = Open(path);
    var errors = 0;
    foreach (var file in files)
    {
        if (file.Document is not { } document)
        {
            Console.WriteLine($"{file.FileName}: error: {file.Problem}");
            errors++;
            continue;
        }

        var problems = document.Validate(workspace.CatalogFor(document));
        foreach (var problem in problems)
        {
            Console.WriteLine($"{file.FileName}: {(problem.IsError ? "error" : "warning")}: {problem.Location}: {problem.Message}");
        }

        errors += problems.Count(problem => problem.IsError);
        if (problems.Count == 0)
        {
            Console.WriteLine($"{file.FileName}: no problems");
        }
    }

    return errors == 0 ? 0 : 1;
}

int Export(string source, string target)
{
    CheckFree(target);
    var document = DataSubDocument.Open(source);
    SafeFile.Write(target, document.ToXml(), createBackup: false);
    Console.WriteLine($"Wrote {target}: {document.Table.Title}, not encrypted.");
    return 0;
}

int Import(string source, string target)
{
    CheckFree(target);
    var document = DataSubDocument.FromXml(File.ReadAllBytes(source));
    if (DataSubTables.ByFileName(Path.GetFileName(target)) is { } named && named != document.Table)
    {
        throw new InvalidOperationException($"{source} holds {document.Table}, and the client reads {named} from a file of that name.");
    }

    var result = document.SaveCopy(target);
    Console.WriteLine($"Wrote {target}: {document.Table.Title}, {result.Size} bytes, key 0x{document.Wrapping.ScrambleKey:X8}."
        + (result.BackupPath is null ? string.Empty : $" The first version is kept as {Path.GetFileName(result.BackupPath)}."));
    return 0;
}

void CheckFree(string target)
{
    if (!force && File.Exists(target))
    {
        throw new IOException($"{target} exists. Give --force to replace it.");
    }
}
