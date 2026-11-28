namespace Brisa.WinUI;

/// <summary>
/// Marks a feature that the dock window creates at startup because it keeps working without a
/// visible tile: task and calendar reminders, focus and timer sessions, and quota readings and
/// alerts. Every other feature is created on first use. A resident feature must stay idle when it
/// has nothing to do, for example usage polls no provider and watches no file unless a quota tile
/// is active or the user refreshes a quota panel.
/// </summary>
internal interface IResidentFeature { }
