using IceSync.Dtos;
using IceSync.Interfaces;
using IceSync.Options;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace IceSync.Client;

public class UniversalLoaderClient : IUniversalLoaderClient
{
    private readonly HttpClient _http;
    private readonly UniversalLoaderOptions _opt;
    private readonly IMemoryCache _cache;
    private readonly ILogger<UniversalLoaderClient> _log;

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private const string TokenCacheKey = "UniversalLoader:JwtToken";

    public UniversalLoaderClient(
        HttpClient http,
        IOptions<UniversalLoaderOptions> opt,
        IMemoryCache cache,
        ILogger<UniversalLoaderClient> log)
    {
        _http = http;
        _opt = opt.Value;
        _cache = cache;
        _log = log;

        _http.BaseAddress = new Uri(_opt.BaseUrl.TrimEnd('/'));
    }

    public async Task<IReadOnlyList<WorkflowDto>> GetWorkflowsAsync(CancellationToken ct)
    {
        var request = await Authed(HttpMethod.Get, _opt.WorkflowsPath, ct);
        var response = await _http.SendAsync(request, ct);

        _log.LogInformation("GET {Path} -> {Status}", _opt.WorkflowsPath, (int)response.StatusCode);

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Workflows failed: {(int)response.StatusCode} {response.ReasonPhrase}. Body: {body}");

        try
        {
            return await response.Content.ReadFromJsonAsync<List<WorkflowDto>>(_json, ct)
                   ?? new List<WorkflowDto>();
        }
        catch (JsonException jex)
        {
            _log.LogError(jex, "Failed to deserialize workflows. Body: {Body}", body);
            throw;
        }
    }

    public async Task<bool> RunWorkflowAsync(int workflowId, bool waitOutput, bool decodeOutputJsonString, CancellationToken ct)
    {
        var path = $"/workflows/{workflowId}/run?waitOutput={waitOutput.ToString().ToLower()}&decodeOutputJsonString={decodeOutputJsonString.ToString().ToLower()}";
        var request = await Authed(HttpMethod.Post, path, ct);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        var resp = await _http.SendAsync(request, ct);
        _log.LogInformation("POST {Path} -> {Status}", path, (int)resp.StatusCode);
        return resp.IsSuccessStatusCode;
    }

    private async Task<HttpRequestMessage> Authed(HttpMethod method, string path, CancellationToken ct)
    {
        var token = await GetTokenAsync(ct);
        var request = new HttpRequestMessage(method, EnsureLeadingSlash(path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (_cache.TryGetValue<string>(TokenCacheKey, out var cached) && !IsTokenExpiring(cached))
        {
            return cached!;
        }

        var authPaths = new[]
        {
            _opt.AuthPath,
            "/v2/authenticate",
            "/oauth2/authenticate"
        }
        .Where(p => !string.IsNullOrWhiteSpace(p))
        .Select(EnsureLeadingSlash)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

        var credentials = new AuthRequest(_opt.ApiCompanyId, _opt.ApiUserId, _opt.ApiUserSecret);
        using var content = new StringContent(JsonSerializer.Serialize(credentials, _json), Encoding.UTF8, "application/json");

        string? token = null;

        foreach (var authPath in authPaths)
        {
            _log.LogInformation("Authenticating at {Path}", authPath);

            var response = await _http.PostAsync(authPath, content, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _log.LogWarning("Auth failed at {Path}: {Code} {Reason}. Body: {Body}",
                    authPath, (int)response.StatusCode, response.ReasonPhrase, raw);
                continue;
            }

            try
            {
                token = ExtractToken(raw);
            }
            catch (JsonException jex)
            {
                _log.LogError(jex, "Auth JSON invalid at {Path}. Body: {Body}", authPath, raw);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(token))
            {
                _log.LogInformation("Auth succeeded at {Path}", authPath);
                break;
            }

            _log.LogWarning("Auth succeeded but token not found at {Path}. Body: {Body}", authPath, raw);
        }

        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Auth response did not contain a token.");

        CacheToken(token!);
        return token!;
    }

    private void CacheToken(string token)
    {
        var options = new MemoryCacheEntryOptions();
        var expiration = ParseJwtExpiryUtc(token);
        if (expiration is not null)
        {
            var absolute = expiration.Value - TimeSpan.FromSeconds(_opt.TokenSkewSeconds);
            if (absolute <= DateTimeOffset.UtcNow)
            {
                absolute = DateTimeOffset.UtcNow.AddMinutes(1);
                options.AbsoluteExpiration = absolute;
            }
        }
        else
        {
            options.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(20);
        }

        _cache.Set(TokenCacheKey, token, options);
    }

    private static string EnsureLeadingSlash(string path)
        => string.IsNullOrEmpty(path) ? "/" : (path[0] == '/' ? path : "/" + path);

    private static string? ExtractToken(string raw)
    {
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;

        if (root.ValueKind == JsonValueKind.String)
        {
            return root.GetString();
        }

        if (root.ValueKind != JsonValueKind.Object) {
            return null;
        }

        if (root.TryGetProperty("token", out var t) && t.ValueKind == JsonValueKind.String)
        {
            return t.GetString();
        }
        if (root.TryGetProperty("jwt", out var j) && j.ValueKind == JsonValueKind.String)
        {
            return j.GetString();
        }
        if (root.TryGetProperty("access_token", out var at) && at.ValueKind == JsonValueKind.String)
        {
            return at.GetString();
        }

        return null;
    }

    private static DateTimeOffset? ParseJwtExpiryUtc(string jwt)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var token = handler.ReadJwtToken(jwt);
            var expUnix = token.Payload.Exp;
            return expUnix is null ? null : DateTimeOffset.FromUnixTimeSeconds(expUnix.Value);
        }
        catch
        {
            return null;
        }
    }

    private bool IsTokenExpiring(string token)
    {
        var exp = ParseJwtExpiryUtc(token);
        return exp is not null && DateTimeOffset.UtcNow >= exp.Value.AddSeconds(-_opt.TokenSkewSeconds);
    }
}
