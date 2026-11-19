namespace Brisa.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("BrisaTests-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
