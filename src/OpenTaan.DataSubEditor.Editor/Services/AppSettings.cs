using System.Text.Json;

namespace OpenTaan.DataSubEditor.Editor.Services;

/// <summary>Small per-user settings file (the folders opened lately), stored as JSON in the app-data folder.</summary>
public sealed class AppSettings
{
    private const int MostRecent = 8;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private string? _filePath;

    public List<string> RecentFolders { get; set; } = [];

    public static string DefaultFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenTaanDataSubEditor", "settings.json");

    public static AppSettings Load() => Load(DefaultFilePath);

    public static AppSettings Load(string filePath)
    {
        AppSettings? settings = null;
        try
        {
            if (File.Exists(filePath))
            {
                settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), JsonOptions);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A broken settings file must never stop the editor from starting.
        }

        settings ??= new AppSettings();
        settings._filePath = filePath;
        return settings;
    }

    public void AddRecent(string folder)
    {
        RecentFolders.RemoveAll(known => string.Equals(known, folder, StringComparison.OrdinalIgnoreCase));
        RecentFolders.Insert(0, folder);
        if (RecentFolders.Count > MostRecent)
        {
            RecentFolders.RemoveRange(MostRecent, RecentFolders.Count - MostRecent);
        }

        Save();
    }

    public void ClearRecent()
    {
        RecentFolders.Clear();
        Save();
    }

    private void Save()
    {
        if (_filePath is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience only.
        }
    }
}
