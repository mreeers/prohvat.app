using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ProhvatApp.Application.Common.Helpers;

public static class TelegramLoginWidgetValidator
{
    public static TelegramWebAppUser? Validate(
        IReadOnlyDictionary<string, string>? fields,
        string? botToken,
        TimeSpan? maxAge = null)
    {
        if (fields == null || fields.Count == 0 || string.IsNullOrWhiteSpace(botToken))
            return null;

        var data = fields
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value ?? string.Empty, StringComparer.Ordinal);

        if (!data.TryGetValue("hash", out var providedHashHex) || string.IsNullOrWhiteSpace(providedHashHex))
            return null;

        if (!data.TryGetValue("auth_date", out var authDateStr) || !long.TryParse(authDateStr, out var authDateUnix))
            return null;

        if (!data.TryGetValue("id", out var idStr) || !long.TryParse(idStr, out var tgId) || tgId <= 0)
            return null;

        var authDate = DateTimeOffset.FromUnixTimeSeconds(authDateUnix);
        var now = DateTimeOffset.UtcNow;
        var allowedAge = maxAge ?? TimeSpan.FromHours(24);
        if (authDate < now - allowedAge || authDate > now + TimeSpan.FromMinutes(5))
            return null;

        var dataCheckString = string.Join(
            "\n",
            data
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

        var secretKey = SHA256.HashData(Encoding.UTF8.GetBytes(botToken.Trim()));
        var computedHash = HMACSHA256.HashData(secretKey, Encoding.UTF8.GetBytes(dataCheckString));

        if (!CryptographicOperations.FixedTimeEquals(computedHash, providedHash))
            return null;

        data.TryGetValue("first_name", out var firstName);
        data.TryGetValue("last_name", out var lastName);
        data.TryGetValue("username", out var username);
        data.TryGetValue("photo_url", out var photoUrl);

        return new TelegramWebAppUser(
            tgId,
            string.IsNullOrWhiteSpace(firstName) ? "Райдер" : firstName!,
            string.IsNullOrWhiteSpace(lastName) ? null : lastName,
            string.IsNullOrWhiteSpace(username) ? null : username,
            string.IsNullOrWhiteSpace(photoUrl) ? null : photoUrl,
            authDate.UtcDateTime);
    }
}
