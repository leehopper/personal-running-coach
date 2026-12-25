using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace RunCoach.Api.Modules.Coaching.Sanitization;

/// <summary>
/// Audits messages after the assembler has sanitized each section. This client leaves message
/// content intact.
/// </summary>
/// <remarks>
/// <para>
/// PII discipline: this client never reads message content into span
/// attributes. It only counts messages and stamps the policy version, so the
/// span payload is safe for any OTel backend (Phoenix Cloud, hosted vendors).
/// </para>
/// <para>
/// Registered in the M.E.AI pipeline via the
/// <c>UseSanitizationAudit()</c> extension once the pipeline is wired up
/// The service is available through dependency injection.
/// </para>
/// </remarks>
/// <param name="innerClient">The inner chat client this audit layer wraps.</param>
public sealed class SanitizationAuditChatClient(IChatClient innerClient) : DelegatingChatClient(innerClient)
{
    /// <summary>Name of the rollup span emitted around the inner client call.</summary>
    internal const string AuditSpanName = "runcoach.llm.sanitization.audit";

    private static readonly ActivitySource Source = new(LayeredPromptSanitizer.ActivitySourceName);

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messages);

        // Buffer the sequence so `StampGuardrailAttributes` (which counts
        // messages) and `base.GetResponseAsync` (which iterates them) cannot
        // double-enumerate a one-shot caller-supplied sequence.
        var bufferedMessages = messages as IReadOnlyCollection<ChatMessage>
            ?? messages.ToArray();

        using var activity = Source.StartActivity(AuditSpanName, ActivityKind.Internal);
        StampGuardrailAttributes(activity, bufferedMessages);

        // Awaiting inside the `using` keeps the span open across the inner
        // call so its duration reflects the actual LLM round-trip rather
        // than collapsing to zero before the returned Task is awaited.
        return await base.GetResponseAsync(bufferedMessages, options, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        // Split out from the iterator so argument validation runs eagerly
        // at call time (sonar S4456) rather than lazily on first MoveNext.
        ArgumentNullException.ThrowIfNull(messages);

        var bufferedMessages = messages as IReadOnlyCollection<ChatMessage>
            ?? messages.ToArray();

        return GetStreamingResponseAsyncCore(bufferedMessages, options, cancellationToken);
    }

    private static void StampGuardrailAttributes(
        Activity? activity,
        IReadOnlyCollection<ChatMessage> messages)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetTag("openinference.span.kind", "GUARDRAIL");
        activity.SetTag("runcoach.sanitization.policy_version", PatternCatalog.PolicyVersion);
        activity.SetTag("runcoach.sanitization.audit.message_count", messages.Count);
    }

    private async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsyncCore(
        IReadOnlyCollection<ChatMessage> messages,
        ChatOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var activity = Source.StartActivity(AuditSpanName, ActivityKind.Internal);
        StampGuardrailAttributes(activity, messages);

        await foreach (var update in base
            .GetStreamingResponseAsync(messages, options, cancellationToken)
            .ConfigureAwait(false))
        {
            yield return update;
        }
    }
}
