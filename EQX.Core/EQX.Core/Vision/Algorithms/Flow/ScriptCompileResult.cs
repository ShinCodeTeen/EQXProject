namespace EQX.Core.Vision.Algorithms
{
    public enum EScriptCompileSeverity
    {
        Hidden,
        Info,
        Warning,
        Error
    }

    public sealed class ScriptCompileDiagnostic
    {
        public EScriptCompileSeverity Severity { get; init; }
        public string Id { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
        public int Line { get; init; }
        public int Column { get; init; }
    }

    public sealed class ScriptCompileResult
    {
        public bool Success { get; init; }
        public IReadOnlyList<ScriptCompileDiagnostic> Diagnostics { get; init; } = Array.Empty<ScriptCompileDiagnostic>();
    }
}
