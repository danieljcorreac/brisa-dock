using System.Runtime.CompilerServices;

namespace Brisa.Core;

public enum UiFailureResponse
{
    /// <summary>The failure is recorded and the application keeps running.</summary>
    Continue,

    /// <summary>The budget is exhausted: flush pending settings and exit.</summary>
    Exit,

    /// <summary>The process state cannot be trusted; let the failure end the process.</summary>
    Terminate,
}

public sealed class UiFailureBudget(TimeProvider clock)
{
    readonly Queue<long> failures = new();
    readonly ConditionalWeakTable<Exception, object> recorded = [];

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

    /// <summary>
    /// Records one failure for the UI action wrapper and the global handler alike. An exception
    /// that reaches both is counted once.
    /// </summary>
    public UiFailureResponse Handle(Exception error)
    {
        if (!IsRecoverable(error))
            return UiFailureResponse.Terminate;
        if (!recorded.TryAdd(error, recorded))
            return UiFailureResponse.Continue;
        return Record() ? UiFailureResponse.Exit : UiFailureResponse.Continue;
    }

    public static bool IsRecoverable(Exception error) =>
        error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);
}
