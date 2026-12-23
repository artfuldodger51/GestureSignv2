using System.Text.Json;

namespace GestureSign.Foundation.Configuration;

public sealed class AccessibilitySettings
{
    public bool LargeControls { get; set; }
    public bool NumberTrails { get; set; } = true;
    public int TouchpadEdgePercent { get; set; } = 8;
    private static AccessibilitySettings _current = new();
    public static AccessibilitySettings Current => System.Threading.Volatile.Read(ref _current);
    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GestureSign V2", "accessibility.json");
    public static void Reload()
    {
        try { System.Threading.Volatile.Write(ref _current, JsonSerializer.Deserialize<AccessibilitySettings>(File.ReadAllText(SettingsPath)) ?? new()); }
        catch { }
    }
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        var temp = SettingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, SettingsPath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        System.Threading.Volatile.Write(ref _current, this);
    }
}
