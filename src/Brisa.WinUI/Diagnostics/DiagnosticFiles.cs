namespace Brisa.WinUI;

internal static class DiagnosticFiles
{
    const long MaxLogBytes = 256 * 1024;
    static readonly object gate = new();

    static string DirectoryPath =>
        Path.Combine(
            AppContext.BaseDirectory,
            LaunchOptions.Current.CheckVisual ? "qa-data" : "data",
            "logs"
        );

    public static void Append(string name, string text)
    {
        lock (gate)
        {
            Directory.CreateDirectory(DirectoryPath);
            string path = Path.Combine(DirectoryPath, name);
            if (File.Exists(path) && new FileInfo(path).Length >= MaxLogBytes)
                File.Move(path, path + ".previous", overwrite: true);
            File.AppendAllText(path, text);
        }
    }

    public static void WriteSnapshot(string name, string text)
    {
        Directory.CreateDirectory(DirectoryPath);
        string path = Path.Combine(DirectoryPath, name);
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
