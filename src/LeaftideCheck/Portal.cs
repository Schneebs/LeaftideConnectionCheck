using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LeaftideCheck;

/// <summary>What the portal tells the tool for this player's one-time link.</summary>
internal sealed class Plan
{
    public string? GameHost { get; set; }
    public int GamePort { get; set; }
    public List<int> HistoryPorts { get; set; } = new();
}

internal sealed record Upload(string Token, string Report);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(Plan))]
[JsonSerializable(typeof(Upload))]
internal sealed partial class PortalJson : JsonSerializerContext { }

internal static partial class Portal
{
    public const int MaxHistoryPorts = 3;

    [GeneratedRegex(@"^LeaftideCheck-(?<token>[A-Za-z0-9_-]{20,64})(?: ?\(\d+\))?$")]
    private static partial Regex FileNamePattern();

    /// <summary>The one-time link token from the file name; the browser may add " (1)". Null: no token.</summary>
    public static string? TokenFromFileName(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        var m = FileNamePattern().Match(Path.GetFileNameWithoutExtension(path));
        return m.Success ? m.Groups["token"].Value : null;
    }

    /// <summary>Reports go only over HTTPS, or to this same computer when developing.</summary>
    public static Uri? ValidPortal(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback)) ? u : null;

    private static HttpClient Client(Uri portal) =>
        new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = portal, Timeout = TimeSpan.FromSeconds(15) };

    public static async Task<Plan?> GetPlanAsync(Uri portal, string token)
    {
        using var http = Client(portal);
        try { return await http.GetFromJsonAsync($"api/connectioncheck/plan?token={Uri.EscapeDataString(token)}", PortalJson.Default.Plan); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { return null; }
    }

    public static async Task<bool> SendAsync(Uri portal, string token, string reportText)
    {
        using var http = Client(portal);
        try
        {
            using var answer = await http.PostAsJsonAsync("api/connectioncheck/report", new Upload(token, reportText), PortalJson.Default.Upload);
            return answer.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }
}
