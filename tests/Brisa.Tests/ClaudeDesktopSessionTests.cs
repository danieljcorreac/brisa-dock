using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClaudeDesktopSessionTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    static string CredentialKey(
        string account = "account",
        string org = "org",
        string host = "https://api.anthropic.com"
    ) => $"acct:{account}|code:{org}:{host}:user:profile user:inference";

    static object Credential(string token = "fixture-secret") =>
        new { token, expiresAt = Now.AddHours(1).ToUnixTimeMilliseconds() };

    static JsonDocument Document(Dictionary<string, object?> data) =>
        JsonDocument.Parse(JsonSerializer.Serialize(data));

    static JsonDocument ValidCredential() => Document(new() { [CredentialKey()] = Credential() });

    [Fact]
    public void Credential_selection_matches_the_signed_in_account_and_redacts_the_secret()
    {
        using var credentialJson = ValidCredential();
        var selected = ClaudeDesktopSession.Select("account", [credentialJson.RootElement], Now);
        Assert.True(
            selected.Identity == "account:org" && !selected.ToString().Contains("fixture-secret"),
            "Desktop credential selection matches the signed-in account and redacts its printable representation"
        );
    }

    [Fact]
    public void Tombstones_cannot_resurrect_a_revoked_credential()
    {
        using var credentialJson = ValidCredential();
        using var revokedCredential = Document(new() { [CredentialKey()] = null });
        Assert.ThrowsAny<ClaudeDesktopSessionException>(() =>
            ClaudeDesktopSession.Select(
                "account",
                [credentialJson.RootElement, revokedCredential.RootElement],
                Now
            )
        );
    }

    [Fact]
    public void Credentials_for_multiple_organizations_are_rejected()
    {
        using var ambiguousCredential = Document(
            new()
            {
                [CredentialKey()] = Credential(),
                [CredentialKey(org: "other")] = Credential("other-fixture-secret"),
            }
        );
        Assert.ThrowsAny<ClaudeDesktopSessionException>(() =>
            ClaudeDesktopSession.Select("account", [ambiguousCredential.RootElement], Now)
        );
    }

    [Fact]
    public void Credentials_for_a_different_host_are_rejected()
    {
        using var wrongCredential = Document(
            new() { [CredentialKey(host: "https://other.example")] = Credential() }
        );
        Assert.ThrowsAny<ClaudeDesktopSessionException>(() =>
            ClaudeDesktopSession.Select("account", [wrongCredential.RootElement], Now)
        );
    }

    [Fact]
    public void Another_signed_in_account_is_never_selected()
    {
        using var credentialJson = ValidCredential();
        Assert.ThrowsAny<ClaudeDesktopSessionException>(() =>
            ClaudeDesktopSession.Select("other-account", [credentialJson.RootElement], Now)
        );
    }

    [Fact]
    public void Authenticated_cache_decrypts_to_readable_credentials()
    {
        using var credentialJson = ValidCredential();
        var aesKey = RandomNumberGenerator.GetBytes(32);
        var cacheBytes = Encrypt(credentialJson.RootElement.GetRawText(), aesKey);
        using var decrypted = ClaudeDesktopSession.DecryptCache(
            Convert.ToBase64String(cacheBytes),
            aesKey
        );
        Assert.True(
            ClaudeDesktopSession.Select("account", [decrypted.RootElement], Now).Identity
                == "account:org",
            "Desktop AES-GCM cache decrypts only an authenticated payload and retains readable JSON after buffer cleanup"
        );
        CryptographicOperations.ZeroMemory(aesKey);
    }

    [Fact]
    public void Tampered_caches_fail_authentication()
    {
        using var credentialJson = ValidCredential();
        var aesKey = RandomNumberGenerator.GetBytes(32);
        var cacheBytes = Encrypt(credentialJson.RootElement.GetRawText(), aesKey);
        cacheBytes[^1] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() =>
        {
            using var invalid = ClaudeDesktopSession.DecryptCache(
                Convert.ToBase64String(cacheBytes),
                aesKey
            );
        });
        CryptographicOperations.ZeroMemory(aesKey);
    }

    /// <summary>Builds a v10 cache blob: marker, nonce, ciphertext and authentication tag.</summary>
    static byte[] Encrypt(string json, byte[] aesKey)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var clear = Encoding.UTF8.GetBytes(json);
        var cipher = new byte[clear.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(aesKey, 16))
            aes.Encrypt(nonce, clear, cipher, tag);
        CryptographicOperations.ZeroMemory(clear);
        return "v10"u8.ToArray().Concat(nonce).Concat(cipher).Concat(tag).ToArray();
    }
}
