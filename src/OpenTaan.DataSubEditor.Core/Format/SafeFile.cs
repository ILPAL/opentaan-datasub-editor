namespace OpenTaan.DataSubEditor.Core.Format;

/// <summary>Writes a file so that one that was there is never left half written, and its first version is kept.</summary>
public static class SafeFile
{
    /// <returns>The path of the backup, when this made one.</returns>
    public static string? Write(string path, byte[] contents, bool createBackup)
    {
        var fullPath = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);

        string? backupPath = null;
        if (createBackup && File.Exists(fullPath) && !File.Exists(fullPath + ".bak"))
        {
            backupPath = fullPath + ".bak";
            File.Copy(fullPath, backupPath);
        }

        var temporary = Path.Combine(folder, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temporary, contents);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }

        return backupPath;
    }
}
