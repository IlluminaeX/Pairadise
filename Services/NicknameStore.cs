using System.IO;
using System.Text.Json;

namespace Pairadise.Services;

/// <summary>Persists MAC address -> nickname in %AppData%\Pairadise\nicknames.json.</summary>
public sealed class NicknameStore
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pairadise");
    static readonly string FilePath = Path.Combine(Dir, "nicknames.json");

    readonly Dictionary<string, string> _map;

    public NicknameStore()
    {
        _map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath));
                if (loaded != null)
                    foreach (var kv in loaded) _map[kv.Key] = kv.Value;
            }
        }
        catch { /* corrupt file: start fresh */ }
    }

    public string Get(string address) => _map.TryGetValue(address, out var n) ? n : "";

    public void Set(string address, string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname)) _map.Remove(address);
        else _map[address] = nickname.Trim();
        Save();
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath,
                JsonSerializer.Serialize(_map, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* non-fatal */ }
    }
}
