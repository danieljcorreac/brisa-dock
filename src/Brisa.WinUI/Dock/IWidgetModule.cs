namespace Brisa.WinUI;

/// <summary>
/// Binds one widget domain's Core descriptors to their WinUI factories. A module receives the
/// capabilities and features it needs through its constructor. Factories run only when a tile is
/// first built, so a module must not create a non-resident feature while registering.
/// </summary>
internal interface IWidgetModule
{
    void Register(WidgetRegistry registry);
}
