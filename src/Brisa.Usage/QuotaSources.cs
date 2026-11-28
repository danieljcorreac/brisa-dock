namespace Brisa.Core;

/// <summary>
/// Persisted identifiers: reading sources are stored in the quota history and compared for
/// equality, so their values must never change. The UI shows them as they are.
/// </summary>
public static class QuotaSources
{
    public const string ClaudeDesktopHistory = "Claude Desktop · historial local";
    public const string ClaudeDesktopDirect = "Claude Desktop · consulta directa";
    public const string ClaudeCodeStatusLine = "Claude Code · statusLine";
}
