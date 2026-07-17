using System.Text.Json;
using System.Text.Json.Serialization;

namespace A2Ray.Core.Persistence;

public sealed class JsonStateStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _path;

    public JsonStateStore(string path)
    {
        _path = path;
    }

    public async Task<AppState> LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return AppState.Empty;
        }

        await using var stream = File.OpenRead(_path);
        var state = await JsonSerializer.DeserializeAsync<AppState>(stream, Options, cancellationToken);
        return state ?? AppState.Empty;
    }

    public async Task SaveAsync(AppState state, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, state, Options, cancellationToken);
    }
}
