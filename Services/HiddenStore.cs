using System.IO;
using System.Text.Json;

namespace Pairadise.Services;

/// <summary>Remembers which devices (by MAC) the user has hidden. Stored in %AppData%\Pairadise\hidden.json.</summary>
public sealed class HiddenStore
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pairadise");
    static readonly string FilePath = Path.Combine(Dir, "hidden.json");

    readonly HashSet<string> _set = new(StringComparer.OrdinalIgnoreCase);

    public HiddenStore()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(FilePath));
                if (list != null) foreach (var a in list) _set.Add(a);
            }
        }
        catch { }
    }

    public bool Contains(string address) => _set.Contains(address);

    public void Set(string address, bool hidden)
    {
        if (hidden) _set.Add(address); else _set.Remove(address);
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_set.OrderBy(x => x)));
        }
        catch { }
    }
}
