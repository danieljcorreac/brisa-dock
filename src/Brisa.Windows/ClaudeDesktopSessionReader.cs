using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Brisa.Core;
using static Brisa.Core.ClaudeDesktopSession;

namespace Brisa.Platform;

public static partial class ClaudeDesktopSessionReader
{
    const string MovedDirectoryExpression = "^claude(_[a-z0-9]+)?$";
    const string PackageDirectoryExpression = "^Claude_[a-z0-9]+$";

    [GeneratedRegex(MovedDirectoryExpression, RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex MovedDirectoryPattern();

    [GeneratedRegex(PackageDirectoryExpression, RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex PackageDirectoryPattern();

    static bool IsDirectory(string path, bool packaged)
    {
        string name = Path.GetFileName(path);
        return System.Globalization.CultureInfo.CurrentCulture.Name is "en-US" or "es-ES"
            ? (packaged ? PackageDirectoryPattern() : MovedDirectoryPattern()).IsMatch(name)
            // Other cultures keep their own case rules; the generated patterns are pinned to en-US.
            : Regex.IsMatch(
                name,
                packaged ? PackageDirectoryExpression : MovedDirectoryExpression,
                RegexOptions.IgnoreCase
            );
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Blob
    {
        public int Length;
        public nint Data;
    }

    internal static partial class Crypt32
    {
        [LibraryImport("crypt32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static partial bool CryptUnprotectData(
            ref Blob input,
            nint description,
            nint entropy,
            nint reserved,
            nint prompt,
            uint flags,
            out Blob output
        );
    }

    static partial class Kernel32
    {
        [LibraryImport("kernel32.dll")]
        internal static partial nint LocalFree(nint memory);
    }

    public static IEnumerable<string> Directories()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string moved = Path.Combine(local, "Claude-Data");
        if (Directory.Exists(moved))
            foreach (
                var dir in Directory
                    .EnumerateDirectories(moved)
                    .Where(d => IsDirectory(d, packaged: false))
            )
                yield return dir;
        yield return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Claude"
        );
        string packages = Path.Combine(local, "Packages");
        if (Directory.Exists(packages))
            foreach (
                var dir in Directory
                    .EnumerateDirectories(packages, "Claude_*")
                    .Where(d => IsDirectory(d, packaged: true))
            )
                yield return Path.Combine(dir, "LocalCache", "Roaming", "Claude");
    }

    static string ReadBounded(string path)
    {
        using var input = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );
        if (input.Length > 4 * 1024 * 1024)
            throw new IOException();
        using var reader = new StreamReader(input);
        char[] data = new char[4 * 1024 * 1024 + 1];
        int count = reader.ReadBlock(data, 0, data.Length);
        if (count == data.Length)
            throw new IOException();
        return new string(data, 0, count);
    }

    static byte[] Unprotect(byte[] encrypted)
    {
        if (!OperatingSystem.IsWindows())
            throw new ClaudeDesktopSessionException(UsageNotice.DesktopSessionWindowsOnly);
        nint memory = Marshal.AllocHGlobal(encrypted.Length);
        var output = new Blob();
        try
        {
            Marshal.Copy(encrypted, 0, memory, encrypted.Length);
            var input = new Blob { Data = memory, Length = encrypted.Length };
            if (
                !Crypt32.CryptUnprotectData(ref input, 0, 0, 0, 0, 1, out output)
                || output.Length != 32
            )
                throw new CryptographicException();
            byte[] key = new byte[output.Length];
            Marshal.Copy(output.Data, key, 0, key.Length);
            return key;
        }
        finally
        {
            if (output.Data != 0)
            {
                Marshal.Copy(
                    new byte[Math.Max(0, output.Length)],
                    0,
                    output.Data,
                    Math.Max(0, output.Length)
                );
                Kernel32.LocalFree(output.Data);
            }
            Marshal.FreeHGlobal(memory);
        }
    }

    public static ClaudeDesktopCredential Read() => Read(TimeProvider.System);

    public static ClaudeDesktopCredential Read(TimeProvider clock)
    {
        try
        {
            foreach (var directory in Directories())
            {
                string path = Path.Combine(directory, "config.json");
                if (!File.Exists(path))
                    continue;
                using var config = JsonDocument.Parse(ReadBounded(path));
                var root = config.RootElement;
                if (
                    !root.TryGetProperty("lastKnownAccountUuid", out var account)
                    || account.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(account.GetString())
                )
                    continue;
                if (
                    !root.TryGetProperty("oauth:tokenCache", out _)
                    && !root.TryGetProperty("oauth:tokenCacheV2", out _)
                )
                    continue;
                using var state = JsonDocument.Parse(
                    ReadBounded(Path.Combine(directory, "Local State"))
                );
                byte[] protectedKey = Convert.FromBase64String(
                    state
                        .RootElement.GetProperty("os_crypt")
                        .GetProperty("encrypted_key")
                        .GetString()
                        ?? ""
                );
                if (protectedKey.Length < 6 || !protectedKey.AsSpan(0, 5).SequenceEqual("DPAPI"u8))
                    throw new CryptographicException();
                byte[] key = Unprotect(protectedKey[5..]);
                var caches = new List<JsonDocument>();
                try
                {
                    foreach (string name in new[] { "oauth:tokenCache", "oauth:tokenCacheV2" })
                        if (
                            root.TryGetProperty(name, out var encoded)
                            && encoded.ValueKind == JsonValueKind.String
                        )
                            caches.Add(DecryptCache(encoded.GetString()!, key));
                    return Select(
                        account.GetString()!,
                        caches.Select(c => c.RootElement),
                        clock.GetLocalNow()
                    );
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(key);
                    foreach (var cache in caches)
                        cache.Dispose();
                }
            }
        }
        catch (Exception e)
            when (e
                    is IOException
                        or UnauthorizedAccessException
                        or JsonException
                        or CryptographicException
                        or FormatException
                        or KeyNotFoundException
                        or InvalidOperationException
            )
        {
            throw new ClaudeDesktopSessionException(UsageNotice.DesktopSessionUnreadable);
        }
        throw new ClaudeDesktopSessionException(UsageNotice.DesktopSessionMissing);
    }
}
