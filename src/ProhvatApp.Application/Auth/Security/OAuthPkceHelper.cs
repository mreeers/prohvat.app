using System;
using System.Security.Cryptography;
using System.Text;

namespace ProhvatApp.Application.Auth.Security;

public static class OAuthPkceHelper
{
    public static string GenerateCodeVerifier()
        => Base64Url(RandomNumberGenerator.GetBytes(64));

    public static string CreateCodeChallenge(string codeVerifier)
        => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));

    public static string GenerateRandomToken(int byteLength = 32)
        => Base64Url(RandomNumberGenerator.GetBytes(byteLength));

    private static string Base64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
