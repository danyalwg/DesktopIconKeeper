using System.Text.Json;

namespace DesktopIconKeeper;

internal sealed class LayoutStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _statePath;

    public LayoutStore()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string directory = Path.Combine(appData, "DesktopIconKeeper");
        Directory.CreateDirectory(directory);
        _statePath = Path.Combine(directory, "layout.json");
    }

    public IconSnapshot Load()
    {
        if (!File.Exists(_statePath))
        {
            return new IconSnapshot();
        }

        try
        {
            string json = File.ReadAllText(_statePath);
            return JsonSerializer.Deserialize<IconSnapshot>(json, SerializerOptions) ?? new IconSnapshot();
        }
        catch
        {
            return new IconSnapshot();
        }
    }

    public void Save(IconSnapshot snapshot)
    {
        string json = JsonSerializer.Serialize(snapshot, SerializerOptions);
        File.WriteAllText(_statePath, json);
    }

    public void Clear()
    {
        if (File.Exists(_statePath))
        {
            File.Delete(_statePath);
        }
    }
}
