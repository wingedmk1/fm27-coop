using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FM27Coop.Core;

/// <summary>Saves and loads the co-op session as JSON, writing through a temp file.</summary>
public static class SessionStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(SessionState state) => JsonSerializer.Serialize(state, Json);

    public static SessionState Deserialize(string json) =>
        JsonSerializer.Deserialize<SessionState>(json, Json) ?? new SessionState();

    public static SessionState Load(string path) =>
        File.Exists(path) ? Deserialize(File.ReadAllText(path)) : new SessionState();

    public static void Save(string path, SessionState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize(state));
        File.Move(tmp, path, overwrite: true);
    }
}
