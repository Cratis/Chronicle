// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Holds the one removal checkpoint a lifecycle owner issued and left running when it ended its turn.
/// </summary>
/// <param name="completed">Called once the effect has finished, to wake the owner so it can record the outcome.</param>
/// <remarks>
/// A checkpoint that calls the namespace's own grains must not hold the owner's turn: those grains may be waiting for
/// the owner, for admission of the same namespace, and would wait until the attempt's deadline. The owner keeps the
/// issued effect here and concludes it on a later turn, without issuing it again. Only the exact issue it was started
/// for can conclude it; anything else, including an owner that lost it by deactivating, recovers as before.
/// </remarks>
public sealed class NamespaceRemovalInFlight(Action? completed = null)
{
    Issue? _issue;
    long _progress;

    /// <summary>Gets the effect started for exactly this issued checkpoint, if it is still held.</summary>
    /// <param name="state">The persisted lifecycle state.</param>
    /// <param name="effect">The held effect, when there is one.</param>
    /// <returns>Whether an effect is held for this exact issue.</returns>
    public bool TryGet(NamespaceLifecycle state, [NotNullWhen(true)] out Task<(NamespaceRemovalStageOutcome Outcome, Exception? Error)>? effect)
    {
        effect = _issue is { } issue && issue.Operation == state.OperationId && issue.Revision == state.Revision && issue.Stage == state.Stage
            ? issue.Effect
            : null;
        return effect is not null;
    }

    /// <summary>Holds an effect started for an issued checkpoint, replacing any earlier one.</summary>
    /// <param name="state">The persisted issued state the effect was started for.</param>
    /// <param name="effect">The running effect.</param>
    public void Hold(NamespaceLifecycle state, Task<(NamespaceRemovalStageOutcome Outcome, Exception? Error)> effect)
    {
        _issue = new(state.OperationId, state.Revision, state.Stage, effect, Interlocked.Read(ref _progress));
        if (completed is not null) effect.ContinueWith(_ => completed(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Current);
    }

    /// <summary>Records progress from the running effect.</summary>
    public void Progressed() => Interlocked.Increment(ref _progress);

    /// <summary>Checks for progress since the effect was held or last checked.</summary>
    /// <returns>Whether the held effect made progress.</returns>
    public bool ProgressedSinceLastCheck()
    {
        var progress = Interlocked.Read(ref _progress);
        if (_issue is not { } issue || issue.Progress == progress) return false;
        _issue = issue with { Progress = progress };
        return true;
    }

    /// <summary>Keeps the same effect bound to the issue after its deadline is extended.</summary>
    /// <param name="renewed">The persisted issue with the extended deadline.</param>
    public void Rebind(NamespaceLifecycle renewed)
    {
        if (_issue is { } issue) _issue = issue with { Revision = renewed.Revision };
    }

    /// <summary>Releases the held effect once its outcome is recorded or abandoned.</summary>
    public void Release() => _issue = null;

    sealed record Issue(Guid Operation, long Revision, NamespaceRemovalStage Stage, Task<(NamespaceRemovalStageOutcome Outcome, Exception? Error)> Effect, long Progress);
}
