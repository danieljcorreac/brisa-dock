namespace Brisa.Core;

public enum QuotaWindowKind
{
    Other,
    Session,
    Week,
    Fable,
}

public static class QuotaWindows
{
    // Persisted identifiers: window labels are stored in the quota history and in alert keys,
    // so their values must never change. The UI shows them as they are.
    public const string Session = "Sesión";
    public const string Week = "Semana";
    public const string Fable = "Fable";
    public const string Day = "Día";
    public const string Unnamed = "Otra cuota";
    public const string ShortSession = "5 h";

    public static QuotaWindowKind KindOf(string label) =>
        label switch
        {
            Session => QuotaWindowKind.Session,
            Week => QuotaWindowKind.Week,
            Fable => QuotaWindowKind.Fable,
            _ => QuotaWindowKind.Other,
        };

    public static QuotaWindowKind DisplayKind(QuotaWindow window) =>
        window.DurationMinutes == 300 ? QuotaWindowKind.Session
        : window.DurationMinutes == 10080 && KindOf(window.Label) != QuotaWindowKind.Fable
            ? QuotaWindowKind.Week
        : KindOf(window.Label);
}
