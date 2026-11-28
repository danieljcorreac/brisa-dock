namespace Brisa.Core;

/// <summary>Row identity for the tasks panel list.</summary>
public static class TaskRows
{
    /// <summary>
    /// Stable row keys in display order. Repeated ids (possible in hand-edited settings) are
    /// told apart by occurrence so every row keeps its own key.
    /// </summary>
    public static (string? Id, int Occurrence)[] Keys(IReadOnlyList<TodoItem> visible)
    {
        var occurrences = new Dictionary<ValueTuple<string?>, int>();
        var keys = new (string? Id, int Occurrence)[visible.Count];
        for (int i = 0; i < visible.Count; i++)
        {
            var id = ValueTuple.Create<string?>(visible[i].Id);
            int occurrence = occurrences.GetValueOrDefault(id);
            occurrences[id] = occurrence + 1;
            keys[i] = (visible[i].Id, occurrence);
        }
        return keys;
    }

    /// <summary>
    /// Whether a mounted row can show <paramref name="next"/> by updating its text and check
    /// state. Archiving changes the row's actions, so that row is rebuilt.
    /// </summary>
    public static bool UpdatesInPlace(TodoItem shown, TodoItem next) =>
        shown.Id == next.Id && shown.Archived == next.Archived;
}
