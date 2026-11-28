namespace Brisa.Core;

public partial class DockSettings
{
    public bool CodexEnabled { get; set; }

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<ClaudeSource>))]
    public ClaudeSource ClaudeSource { get; set; } = ClaudeSource.Code;
    public bool ClaudeDesktopDirect { get; set; }
    public string? CodexExecutable { get; set; }
}
