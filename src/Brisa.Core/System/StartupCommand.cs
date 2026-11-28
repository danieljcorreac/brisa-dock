namespace Brisa.Core;

public static class StartupCommand
{
    public static string Build(string executable)
    {
        if (
            string.IsNullOrWhiteSpace(executable)
            || !executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || executable.IndexOfAny(['"', '\r', '\n']) >= 0
        )
            throw Failure.Argument(FailureCode.StartupExecutableInvalid, nameof(executable));
        string command = "\"" + executable + "\"";
        if (command.Length > 260)
            throw Failure.Argument(FailureCode.StartupPathTooLong, nameof(executable));
        return command;
    }
}
