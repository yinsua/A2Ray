using System.Text.Json;

namespace A2Ray.Core.Geo;

public sealed class HttpGeoLookupService : IGeoLookupService
{
    private readonly HttpClient _httpClient;
    private readonly Func<string, Uri> _endpointFactory;

    public HttpGeoLookupService(HttpClient httpClient, Func<string, Uri> endpointFactory)
    {
        _httpClient = httpClient;
        _endpointFactory = endpointFactory;
    }

    public async Task<GeoLocation?> LookupAsync(string ipAddress, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(_endpointFactory(ipAddress), cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var root = document.RootElement;

        var country = ReadString(root, "country_name") ?? ReadString(root, "country");
        if (string.IsNullOrWhiteSpace(country))
        {
            return null;
        }

        return new GeoLocation(
            Country: country,
            Region: ReadString(root, "region") ?? ReadString(root, "regionName"),
            City: ReadString(root, "city"),
            Asn: ReadString(root, "asn") ?? ReadString(root, "org"));
    }

    private static string? ReadString(JsonElement element, string property)
    {
        return element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
