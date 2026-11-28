using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>Sound and media widgets. Each feature is created when its tile is first built.</summary>
internal sealed class MediaModule(Func<SoundFeature> sound, Func<MediaFeature> media)
    : IWidgetModule
{
    public void Register(WidgetRegistry registry)
    {
        registry.Add(MediaWidgets.Sound, _ => sound());
        registry.Add(MediaWidgets.Music, _ => media());
    }
}
