namespace Brisa.Core;

public readonly record struct DockPalette(bool Light, bool Midnight, bool Translucent)
{
    public string Background =>
        Light ? "#EEF3FA"
        : Midnight ? "#111722"
        : "#26364A";
    public string Text => Light ? "#192234" : "#F1F3FA";
    public string Muted =>
        Light ? "#59677D"
        : Translucent ? "#D0D7E5"
        : "#A8B2C5";
    public string Surface =>
        Light ? "#C8FFFFFF"
        : Translucent ? "#68202A3A"
        : Midnight ? "#FF1B2331"
        : "#FF304155";
    public string Accent => Light ? "#326E62" : "#B9E9D6";
    public string Tile => Light ? "#60FFFFFF" : "#13FFFFFF";
    public string MetricAccent => Light ? "#467C6C" : "#B8E5D4";
    public string ValidationInk => Light ? "#AE3535" : "#F4ABAB";
}
