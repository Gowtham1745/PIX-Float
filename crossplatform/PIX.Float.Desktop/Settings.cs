using System.Text.Json;

namespace PIX.Float.Desktop;

// Kept in its own file so it never overwrites the Windows app's settings.json
internal sealed class Settings
{
    public double Volume { get; set; } = 100;
    public double Fade { get; set; } = 100;
    public double Width { get; set; } = 960;
    public double Height { get; set; } = 600;
    public bool AlwaysOnTop { get; set; }

    private static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PIXFloat");
    private static string FilePath => Path.Combine(Folder, "desktop-settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
