namespace Brisa.Core;

/// <summary>
/// Creates framework exceptions that keep the type callers already catch and carry a
/// <see cref="FailureCode"/> instead of user-facing text. The UI layer resolves the text.
/// </summary>
public static class Failure
{
    const string CodeKey = "Brisa.FailureCode";

    public static InvalidDataException InvalidData(FailureCode code, Exception? inner = null) =>
        Tag(new InvalidDataException(code.ToString(), inner), code);

    public static IOException IO(FailureCode code) => Tag(new IOException(code.ToString()), code);

    public static FormatException Format(FailureCode code) =>
        Tag(new FormatException(code.ToString()), code);

    public static ArgumentException Argument(FailureCode code, string? parameter = null) =>
        Tag(new ArgumentException(code.ToString(), parameter), code);

    /// <summary>The failure code carried by the exception, if it was created by this class.</summary>
    public static FailureCode? CodeOf(Exception error) =>
        error.Data[CodeKey] is FailureCode code ? code : null;

    static T Tag<T>(T error, FailureCode code)
        where T : Exception
    {
        error.Data[CodeKey] = code;
        return error;
    }
}
