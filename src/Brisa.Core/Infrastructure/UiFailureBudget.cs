namespace Brisa.Core;

public sealed class UiFailureBudget(TimeProvider clock)
{
    readonly Queue<long> failures = new();

    public bool Record()
    {
        long now = clock.GetTimestamp();
        while (
            failures.TryPeek(out long oldest)
            && clock.GetElapsedTime(oldest, now) >= TimeSpan.FromMinutes(1)
        )
            failures.Dequeue();
        failures.Enqueue(now);
        return failures.Count > 3;
    }

    public static bool IsRecoverable(Exception error) =>
        error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
}
