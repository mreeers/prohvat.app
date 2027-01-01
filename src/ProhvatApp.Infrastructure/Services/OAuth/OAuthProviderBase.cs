using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services.OAuth;

public abstract class OAuthProviderBase : IExternalAuthProvider
{
    protected static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public abstract string Name { get; }
    public abstract string DisplayName { get; }
    public abstract bool IsEnabled { get; }

    public abstract Task<string> BuildAuthorizationUrlAsync(
        string state,
        string codeChallenge,
        CancellationToken cancellationToken = default);

    public abstract Task<ExternalAuthUserInfo> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default);

    public virtual Task<ExternalAuthUserInfo?> ValidateInitDataAsync(
        string initData,
        CancellationToken cancellationToken = default)
        => Task.FromResult<ExternalAuthUserInfo?>(null);

    protected static string AppendQuery(string url, IDictionary<string, string?> parameters)
    {
        var separator = url.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        var query = string.Join("&", parameters
            .Where(kv => kv.Value != null)
            .Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value!)}"));
        return $"{url}{separator}{query}";
    }

    protected static string RequireSetting(string? value, string key)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"Параметр OAuth {key} не настроен.");
        return value.Trim();
    }

    protected static async Task<JsonDocument> PostFormAsync(
        string url,
        IDictionary<string, string> form,
        CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await Http.PostAsync(url, content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"OAuth provider вернул HTTP {(int)response.StatusCode} при обмене кода.");
        return JsonDocument.Parse(body);
    }

    protected static async Task<JsonDocument> GetJsonAsync(
        string url,
        string? accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(accessToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await Http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"OAuth provider вернул HTTP {(int)response.StatusCode} при получении профиля.");
        return JsonDocument.Parse(body);
    }

    protected static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    protected static string? GetStringProperty(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetProperty(element, name, out var value))
                continue;

            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    var str = value.GetString();
                    if (!string.IsNullOrWhiteSpace(str))
                        return str;
                    break;
                case JsonValueKind.Number:
                    return value.GetRawText();
            }
        }
        return null;
    }

    protected static string? GetNestedStringProperty(
        JsonElement element,
        string containerName,
        params string[] names)
    {
        if (TryGetProperty(element, containerName, out var container) && container.ValueKind == JsonValueKind.Object)
            return GetStringProperty(container, names);
        return null;
    }

    protected static string? GetFirstArrayStringProperty(JsonElement element, string propertyName)
    {
        if (!TryGetProperty(element, propertyName, out var value) || value.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                return item.GetString();
        }
        return null;
    }

    protected static string? JoinName(params string?[] parts)
    {
        var nonEmpty = parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).ToArray();
        return nonEmpty.Length > 0 ? string.Join(" ", nonEmpty) : null;
    }
}
