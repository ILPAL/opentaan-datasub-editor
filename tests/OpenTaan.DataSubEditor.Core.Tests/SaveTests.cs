using OpenTaan.DataSubEditor.Core.Editing;
using OpenTaan.DataSubEditor.Core.Format;
using OpenTaan.DataSubEditor.Core.Model;
using OpenTaan.DataSubEditor.Core.Schema;

namespace OpenTaan.DataSubEditor.Core.Tests;

public class SaveTests
{
    [Fact]
    public void Saving_keeps_the_key_and_the_first_version_only()
    {
        using var folder = new TemporaryFolder();
        var path = folder.File("data07.0m");
        var wrapping = new DataSubWrapping(Compressed: true, 0x0BADF00D);
        var table = Samples.Table("data07.0m");
        File.WriteAllBytes(path, DataSubContainer.Wrap(table.Codec.Encode(Samples.Full(table)), wrapping));
        var first = File.ReadAllBytes(path);

        var document = DataSubDocument.Open(path);
        document.Set(document.First("Map"), "name", "một");
        Assert.Equal(path + ".bak", document.Save().BackupPath);
        Assert.Empty(document.GetChanges());
        document.Set(document.First("Map"), "name", "hai");
        Assert.Null(document.Save().BackupPath);

        Assert.Equal(first, File.ReadAllBytes(path + ".bak"));
        var read = DataSubDocument.Open(path);
        Assert.Equal(wrapping, read.Wrapping);
        Assert.Equal("hai", read.First("Map").GetValue("name"));
        Assert.Equal(2, Directory.GetFiles(folder.Path).Length);
    }

    [Fact]
    public void A_table_with_an_error_leaves_the_file_as_it_was()
    {
        using var folder = new TemporaryFolder();
        var path = Write(folder, "data07.0m");
        var before = File.ReadAllBytes(path);
        var document = DataSubDocument.Open(path);
        document.Set(document.First("Map"), "id", "nhiều");

        Assert.Throws<InvalidOperationException>(() => document.Save());

        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Undo_after_a_save_shows_as_a_change_again()
    {
        using var folder = new TemporaryFolder();
        var document = DataSubDocument.Open(Write(folder, "data07.0m"));
        document.Set(document.First("Map"), "name", "một");
        document.Save();
        document.Set(document.First("Map"), "name", "hai");

        document.History.Undo();
        Assert.Empty(document.GetChanges());
        document.History.Undo();
        Assert.Single(document.GetChanges());
    }

    [Fact]
    public void A_copy_does_not_change_what_is_opened()
    {
        using var folder = new TemporaryFolder();
        var document = DataSubDocument.Open(Write(folder, "data07.0m"));
        document.Set(document.First("Map"), "name", "một");

        document.SaveCopy(folder.File("copy.0m"));

        Assert.Single(document.GetChanges());
        Assert.Equal("một", DataSubDocument.Open(folder.File("copy.0m")).First("Map").GetValue("name"));
    }

    [Fact]
    public void A_folder_opens_its_tables_in_order_and_says_what_is_wrong_with_the_others()
    {
        using var folder = new TemporaryFolder();
        Write(folder, "data07.0m");
        Write(folder, "data00.0m");
        File.Copy(folder.File("data07.0m"), folder.File("a-variant.0m"));
        File.WriteAllText(folder.File("data01.0m"), "damaged");
        File.WriteAllText(folder.File("other.0m"), "of another kind");
        File.WriteAllText(folder.File("notes.txt"), string.Empty);

        var workspace = DataSubWorkspace.Open(folder.Path);

        Assert.Equal(["data00.0m", "data01.0m", "data07.0m", "a-variant.0m"], workspace.Files.Select(file => file.FileName));
        Assert.Equal(["data01.0m"], workspace.Files.Where(file => file.Problem is not null).Select(file => file.FileName));
        Assert.Contains(DataSubWorkspace.Open(folder.Path, folder.File("other.0m")).Files, file => file is { FileName: "other.0m", Document: null });
        Assert.True(workspace.CatalogFor(workspace.Files[2].Document!).Covers(RefKind.Item));
    }

    private static string Write(TemporaryFolder folder, string name)
    {
        var path = folder.File(name);
        File.WriteAllBytes(path, Samples.Document(Samples.Table(name)).Encode());
        return path;
    }
}
