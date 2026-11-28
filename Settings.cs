using System.IO;
using System.Text.Json;

namespace HeartRateWidget;

/// <summary>Remembered between runs in %APPDATA%\HeartRateWidget\settings.json.</summary>
public sealed class Settings
{
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Opacity { get; set; } = 0.94;
    public int SpanSeconds { get; set; } = 300;
    public int? MaxHr { get; set; }
    public string? DeviceName { get; set; }
    public bool Topmost { get; set; } = true;
    public string Theme { get; set; } = "classic";
    public string Size { get; set; } = "normal";

    /// <summary>False in demo mode, so trying things out never changes the real settings.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Persist { get; set; } = true;

    private static readonly string FilePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "HeartRateWidget", "settings.json");

    public static Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
        }
        catch
        {
            return new Settings();
        }
    }

    public void Save()
    {
        if (!Persist) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Not worth interrupting the widget over.
        }
    }
}
