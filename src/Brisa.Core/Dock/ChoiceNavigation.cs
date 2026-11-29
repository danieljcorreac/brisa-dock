namespace Brisa.Core;

public enum ChoiceMove
{
    Previous,
    Next,
    First,
    Last,
}

/// <summary>Keyboard movement within a radio group of choice cards; it wraps at either end.</summary>
public static class ChoiceNavigation
{
    public static int Move(int current, int count, ChoiceMove move)
    {
        if (count <= 0)
            return -1;
        current = Math.Clamp(current, 0, count - 1);
        return move switch
        {
            ChoiceMove.First => 0,
            ChoiceMove.Last => count - 1,
            ChoiceMove.Previous => (current - 1 + count) % count,
            _ => (current + 1) % count,
        };
    }
}
