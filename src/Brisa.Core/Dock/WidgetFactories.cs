namespace Brisa.Core;

public sealed class WidgetFactories<TWidget>
{
    readonly Dictionary<string, WidgetDefinition> definitions;
    readonly Dictionary<string, Func<TWidget>> factories = new(StringComparer.Ordinal);

    public WidgetFactories(IEnumerable<WidgetDefinition> catalog) =>
        definitions = catalog.ToDictionary(definition => definition.Id, StringComparer.Ordinal);

    public void Register(string id, Func<TWidget> factory)
    {
        if (!definitions.ContainsKey(id))
            throw new InvalidOperationException($"Unknown widget factory '{id}'.");
        factories.Add(id, factory);
    }

    public void Register(string id, Func<WidgetDefinition, TWidget> factory)
    {
        if (!definitions.TryGetValue(id, out var definition))
            throw new InvalidOperationException($"Unknown widget factory '{id}'.");
        factories.Add(id, () => factory(definition));
    }

    public void ValidateRegistration()
    {
        foreach (var id in definitions.Keys)
            if (!factories.ContainsKey(id))
                throw new InvalidOperationException($"No widget factory for '{id}'.");
    }

    public TWidget Create(string id) => factories[id]();
}
