namespace Asistente.Api.Ai;

/// <summary>Settings under <c>Ai</c>. The key never lives in the repository: user-secrets, <c>Ai__ApiKey</c> or <c>ANTHROPIC_API_KEY</c>.</summary>
public sealed class AiOptions
{
    public const string FakeProvider = "fake";
    public const string ClaudeProvider = "claude";

    /// <summary><c>fake</c> (default, no network) or <c>claude</c>.</summary>
    public string Provider { get; set; } = FakeProvider;

    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>Thinking effort for the Claude provider: low, medium (default), high, xhigh or max.</summary>
    public string Effort { get; set; } = "medium";

    public int MaxTokens { get; set; } = 16000;

    public string? ApiKey { get; set; }

    /// <summary>Pause between fake deltas, so the panel shows the text arriving. 0 in tests.</summary>
    public int FakeDelayMs { get; set; } = 25;

    /// <summary>How many previous question/answer pairs travel with a new question.</summary>
    public int HistoryTurns { get; set; } = 3;
}
