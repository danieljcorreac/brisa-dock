using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Brisa.Core;

public sealed class ClaudeDesktopCredential(string token, string identity)
{
    internal string Token { get; } = token;
    public string Identity { get; } = identity;

    public override string ToString() => "Claude Desktop session (redacted)";
}

public sealed class ClaudeDesktopSessionException(string message) : Exception(message);

public static partial class ClaudeDesktopSession
{
    [GeneratedRegex(@"^acct:([^|]+)\|([^:]+):([^:]+):(https://api\.anthropic\.com):(.+)$")]
    private static partial Regex AccountEntryPattern();

    public static JsonDocument DecryptCache(string encoded, byte[] key)
    {
        byte[] data = Convert.FromBase64String(encoded);
        byte[] plain = new byte[Math.Max(0, data.Length - 31)];
        try
        {
            if (data.Length < 32 || !data.AsSpan(0, 3).SequenceEqual("v10"u8))
                throw new CryptographicException();
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(
                data.AsSpan(3, 12),
                data.AsSpan(15, data.Length - 31),
                data.AsSpan(data.Length - 16),
                plain
            );
            return JsonDocument.Parse(Encoding.UTF8.GetString(plain));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            CryptographicOperations.ZeroMemory(data);
        }
    }

    public static ClaudeDesktopCredential Select(
        string account,
        IEnumerable<JsonElement> caches,
        DateTimeOffset now
    )
    {
        var entries = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var cache in caches)
            if (cache.ValueKind == JsonValueKind.Object)
                foreach (var entry in cache.EnumerateObject())
                    entries[entry.Name] = entry.Value;
        var candidates = new List<(string Token, string Org, long Expires, bool Inference)>();
        foreach (var (name, value) in entries)
        {
            var match = AccountEntryPattern().Match(name);
            if (
                !match.Success
                || !match.Groups[1].Value.Equals(account, StringComparison.OrdinalIgnoreCase)
                || !match.Groups[5].Value.Split(' ').Contains("user:profile")
                || value.ValueKind != JsonValueKind.Object
            )
                continue;
            if (
                !value.TryGetProperty("token", out var token)
                || token.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(token.GetString())
                || !value.TryGetProperty("expiresAt", out var expires)
                || expires.ValueKind != JsonValueKind.Number
                || !expires.TryGetInt64(out long at)
                || at <= now.AddSeconds(30).ToUnixTimeMilliseconds()
            )
                continue;
            candidates.Add(
                (
                    token.GetString()!,
                    match.Groups[3].Value,
                    at,
                    match.Groups[5].Value.Split(' ').Contains("user:inference")
                )
            );
        }
        if (candidates.Count == 0)
            throw new ClaudeDesktopSessionException(
                "Abre Claude Desktop para renovar su sesión de cuenta y vuelve a actualizar."
            );
        if (candidates.Select(c => c.Org).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            throw new ClaudeDesktopSessionException(
                "Desktop tiene sesiones de varias organizaciones. No se consultará una cuenta ambigua."
            );
        var selected = candidates
            .OrderByDescending(c => c.Inference)
            .ThenByDescending(c => c.Expires)
            .First();
        return new(selected.Token, account + ":" + selected.Org);
    }
}
