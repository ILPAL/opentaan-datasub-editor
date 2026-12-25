using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Tests;

/// <summary>
/// A test over the client's own files, which are not in this repository. It runs for the files there are in the folder
/// OPENTAAN_DATASUB names, or in <c>fixtures</c> beside the tests, and is skipped for the others.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ClientFileTheoryAttribute : TheoryAttribute
{
    public ClientFileTheoryAttribute()
    {
        if (ClientFileTests.Folder is null)
        {
            Skip = "Set OPENTAAN_DATASUB to the client's DataSub folder to run this.";
        }
    }
}

public class ClientFileTests
{
    public static string? Folder { get; } = FindFolder();

    public static TheoryData<string> Files =>
        [.. DataSubTables.All.Select(table => table.FileName).Where(name => Folder is null || File.Exists(Path.Combine(Folder, name)))];

    [ClientFileTheory]
    [MemberData(nameof(Files))]
    public void The_clients_own_records_are_written_back_byte_for_byte(string name)
    {
        var file = File.ReadAllBytes(Path.Combine(Folder!, name));
        var records = DataSubContainer.Unwrap(file, out var wrapping);

        var document = DataSubDocument.Decode(file, name);

        Assert.Equal(name, document.Table.FileName);
        Assert.True(document.KeepsRecords);
        Assert.Equal(records, DataSubContainer.Unwrap(document.Encode(), out var written));
        Assert.Equal(wrapping, written);
        Assert.Equal(records, DataSubDocument.FromXml(document.ToXml()).Records());
        Assert.DoesNotContain(document.Validate(), problem => problem.IsError);
    }

    private static string? FindFolder()
    {
        if (Environment.GetEnvironmentVariable("OPENTAAN_DATASUB") is { Length: > 0 } named)
        {
            return Directory.Exists(named) ? named : throw new DirectoryNotFoundException($"OPENTAAN_DATASUB names {named}, which does not exist.");
        }

        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var fixtures = Path.Combine(folder.FullName, "fixtures");
            if (Directory.Exists(fixtures) && DataSubTables.All.Any(table => File.Exists(Path.Combine(fixtures, table.FileName))))
            {
                return fixtures;
            }
        }

        return null;
    }
}
