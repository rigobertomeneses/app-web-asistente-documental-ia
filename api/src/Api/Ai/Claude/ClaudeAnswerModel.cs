using System.Runtime.CompilerServices;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Asistente.Api.Ai.Prompt;
using Asistente.Api.Contracts;

namespace Asistente.Api.Ai.Claude;

/// <summary>
/// Claude provider through the official C# SDK (ADR 0003, 0005). Each source travels as its own plain-text document
/// block with citations enabled; the fixed system prompt is cached; thinking is adaptive with a configurable effort;
/// the server-side fallback answers refusals. It streams text and citation deltas as <see cref="AnswerEvent"/>s.
/// </summary>
public sealed partial class ClaudeAnswerModel : IAnswerModel, IDisposable
{
    /// <summary>Beta header that enables <c>fallbacks</c> on the Messages API.</summary>
    public const string FallbackBeta = "server-side-fallback-2026-07-01";

    private readonly AiOptions options;
    private readonly IPromptBuilder promptBuilder;
    private readonly ILogger<ClaudeAnswerModel> logger;
    private readonly Lazy<AnthropicClient> client;

    public ClaudeAnswerModel(AiOptions options, IPromptBuilder promptBuilder, ILogger<ClaudeAnswerModel> logger)
    {
        this.options = options;
        this.promptBuilder = promptBuilder;
        this.logger = logger;
        // Built on first use, so the API starts (and /health answers) even before a key is configured.
        client = new Lazy<AnthropicClient>(() => new AnthropicClient { ApiKey = ResolveApiKey(options) });
    }

    public string Provider => AiOptions.ClaudeProvider;

    public string Model => options.Model;

    public void Dispose()
    {
        if (client.IsValueCreated)
        {
            client.Value.Dispose();
        }
    }

    public async IAsyncEnumerable<AnswerEvent> StreamAsync(
        AnswerRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var prompt = promptBuilder.Build(request);
        var parameters = BuildParameters(prompt, request.History, options);
        var state = new StreamState(options.Model);

        var stream = client.Value.Beta.Messages.CreateStreaming(parameters, cancellationToken);
        var enumerator = stream.GetAsyncEnumerator(cancellationToken);
        try
        {
            while (true)
            {
                BetaRawMessageStreamEvent current;
                try
                {
                    if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                    {
                        break;
                    }
                    current = enumerator.Current;
                }
                catch (Exception) when (cancellationToken.IsCancellationRequested)
                {
                    state.Cancelled = true;
                    break;
                }
                catch (AnthropicException ex)
                {
                    LogModelFailure(logger, ex.GetType().Name, ex);
                    throw new ModelUnavailableException("The model call failed after the SDK retries.", ex);
                }
                catch (HttpRequestException ex)
                {
                    LogModelFailure(logger, ex.GetType().Name, ex);
                    throw new ModelUnavailableException("The model call failed after the SDK retries.", ex);
                }

                foreach (var answerEvent in Translate(current, state, prompt.Documents))
                {
                    yield return answerEvent;
                }
            }
        }
        finally
        {
            try
            {
                await enumerator.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested)
            {
                // The stream was torn down by the cancellation; nothing left to release.
            }
        }

        var stopReason = state.Cancelled ? "cancelled" : state.StopReason == "refusal" ? "refused" : "completed";
        yield return new AnswerCompleted(stopReason, state.Usage(), state.Model, AiOptions.ClaudeProvider);
    }

    internal static MessageCreateParams BuildParameters(PromptParts prompt, IReadOnlyList<ConversationTurn> history, AiOptions options)
    {
        var content = new List<BetaContentBlockParam>();
        foreach (var document in prompt.Documents)
        {
            content.Add(new BetaRequestDocumentBlock
            {
                Source = new BetaPlainTextSource { Data = document.Text },
                Title = document.Title,
                Citations = new BetaCitationsConfigParam { Enabled = true },
            });
        }
        content.Add(new BetaTextBlockParam { Text = prompt.Question });

        var messages = new List<BetaMessageParam>();
        foreach (var turn in history)
        {
            messages.Add(turn.Role == "assistant"
                ? new BetaAssistantMessageParam { Content = turn.Text }
                : new BetaUserMessageParam { Content = turn.Text });
        }
        messages.Add(new BetaUserMessageParam { Content = content });

        return new MessageCreateParams
        {
            Model = options.Model,
            MaxTokens = options.MaxTokens,
            System = new List<BetaTextBlockParam>
            {
                new() { Text = prompt.System, CacheControl = new BetaCacheControlEphemeral() },
            },
            Messages = messages,
            Thinking = new BetaThinkingConfigAdaptive(),
            OutputConfig = new BetaOutputConfig { Effort = ParseEffort(options.Effort) },
            Betas = [FallbackBeta],
            Fallbacks = new Default(),
        };
    }

    internal static Effort ParseEffort(string? effort) => effort?.Trim().ToUpperInvariant() switch
    {
        "LOW" => Effort.Low,
        "HIGH" => Effort.High,
        "XHIGH" => Effort.Xhigh,
        "MAX" => Effort.Max,
        _ => Effort.Medium,
    };

    private static string ResolveApiKey(AiOptions options)
    {
        var key = !string.IsNullOrWhiteSpace(options.ApiKey)
            ? options.ApiKey
            : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ModelUnavailableException("Ai:Provider is claude but no key is configured (Ai__ApiKey or ANTHROPIC_API_KEY).");
        }
        return key;
    }

    private static IEnumerable<AnswerEvent> Translate(
        BetaRawMessageStreamEvent streamEvent, StreamState state, IReadOnlyList<PromptDocument> documents)
    {
        if (streamEvent.TryPickStart(out var start))
        {
            state.Model = ModelName(start.Message.Model.ToString());
            state.InputTokens = start.Message.Usage.InputTokens;
            state.CacheReadTokens = start.Message.Usage.CacheReadInputTokens ?? 0;
            state.CacheWriteTokens = start.Message.Usage.CacheCreationInputTokens ?? 0;
            state.OutputTokens = start.Message.Usage.OutputTokens;
        }
        else if (streamEvent.TryPickContentBlockStart(out var blockStart))
        {
            // A refusal answered by the fallback model arrives as a "fallback" block; what follows comes from `to`.
            if (blockStart.ContentBlock.TryPickBetaFallback(out var fallback))
            {
                state.Model = ModelName(fallback.To.Model.ToString());
            }
        }
        else if (streamEvent.TryPickContentBlockDelta(out var blockDelta))
        {
            if (blockDelta.Delta.TryPickText(out var text))
            {
                yield return new AnswerDelta(text.Text);
            }
            else if (blockDelta.Delta.TryPickCitations(out var citationDelta)
                && citationDelta.Citation.TryPickBetaCitationCharLocation(out var location))
            {
                var index = (int)location.DocumentIndex;
                // An index outside what we sent maps to chunk 0, which the validator rejects and logs.
                var chunkId = index >= 0 && index < documents.Count ? documents[index].ChunkId : 0;
                yield return new AnswerCitation(
                    chunkId, location.CitedText, (int)location.StartCharIndex, (int)location.EndCharIndex);
            }
        }
        else if (streamEvent.TryPickDelta(out var messageDelta))
        {
            state.StopReason = messageDelta.Delta.StopReason?.Raw();
            state.OutputTokens = messageDelta.Usage.OutputTokens;
            state.InputTokens = messageDelta.Usage.InputTokens ?? state.InputTokens;
            state.CacheReadTokens = messageDelta.Usage.CacheReadInputTokens ?? state.CacheReadTokens;
            state.CacheWriteTokens = messageDelta.Usage.CacheCreationInputTokens ?? state.CacheWriteTokens;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Claude call failed ({ExceptionType}); answering model_unavailable")]
    private static partial void LogModelFailure(ILogger logger, string exceptionType, Exception exception);

    /// <summary>
    /// The SDK's model value prints as JSON (<c>"claude-opus-5-5"</c>, quotes included). Without trimming, the name
    /// would not match the price table and every answer would be recorded as costing 0.
    /// </summary>
    internal static string ModelName(string raw) => raw.Trim().Trim('"');

    private sealed class StreamState(string model)
    {
        public string Model { get; set; } = model;
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long CacheReadTokens { get; set; }
        public long CacheWriteTokens { get; set; }
        public string? StopReason { get; set; }
        public bool Cancelled { get; set; }

        public TokenUsage Usage() =>
            new((int)InputTokens, (int)OutputTokens, (int)CacheReadTokens, (int)CacheWriteTokens);
    }
}
