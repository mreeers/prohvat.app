using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ProhvatApp.Application.Common.Helpers;

public record TelegramWebAppUser(
    long Id,
    string FirstName,
    string? LastName,
    string? Username,
    string? PhotoUrl,
    DateTime AuthDate);

public static class TelegramInitDataValidator
{
    public static TelegramWebAppUser? ValidateInitData(
        string? initData,
        string? botToken,
        TimeSpan? maxAge = null)
    {
        if (string.IsNullOrWhiteSpace(initData) || string.IsNullOrWhiteSpace(botToken))
            return null;

        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in initData.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eqIdx = part.IndexOf('=');
            if (eqIdx <= 0) continue;

            var key = WebUtility.UrlDecode(part[..eqIdx]);
            var value = WebUtility.UrlDecode(part[(eqIdx + 1)..]);
            pairs[key] = value;
        }

        if (!pairs.TryGetValue("hash", out var providedHashHex) || string.IsNullOrWhiteSpace(providedHashHex))
            return null;

        if (!pairs.TryGetValue("auth_date", out var authDateStr) || !long.TryParse(authDateStr, out var authDateUnix))
            return null;

        if (!pairs.TryGetValue("user", out var userJson) || string.IsNullOrWhiteSpace(userJson))
            return null;

        var authDate = DateTimeOffset.FromUnixTimeSeconds(authDateUnix);
        var now = DateTimeOffset.UtcNow;
        var allowedAge = maxAge ?? TimeSpan.FromHours(24);
        if (authDate < now - allowedAge || authDate > now + TimeSpan.FromMinutes(5))
            return null;

        var dataCheckString = string.Join(
            "\n",
            pairs
                .Where(kv => !string.Equals(kv.Key, "hash", StringComparison.Ordinal))
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{kv.Key}={kv.Value}"));

        byte[] providedHash;
        try
        {
            providedHash = Convert.FromHexString(providedHashHex.Trim());
        }
        catch
        {
            return null;
        }

        var secretKey = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes("WebAppData"),
            Encoding.UTF8.GetBytes(botToken.Trim()));

        var computedHash = HMACSHA256.HashData(
            secretKey,
            Encoding.UTF8.GetBytes(dataCheckString));

        if (!CryptographicOperations.FixedTimeEquals(computedHash, providedHash))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(userJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out var tgId))
                return null;

            var firstName = root.TryGetProperty("first_name", out var fnEl) ? fnEl.GetString() ?? "Райдер" : "Райдер";
            var lastName = root.TryGetProperty("last_name", out var lnEl) ? lnEl.GetString() : null;
            var username = root.TryGetProperty("username", out var unEl) ? unEl.GetString() : null;
            var photoUrl = root.TryGetProperty("photo_url", out var phEl) ? phEl.GetString() : null;

            return new TelegramWebAppUser(tgId, firstName, lastName, username, photoUrl, authDate.UtcDateTime);
        }
        catch
        {
            return null;
        }
    }
}
