// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    Task? _catchUpSnapshotWrite;

    /// <inheritdoc/>
    protected override async Task WriteStateAsync()
    {
        if (!await MayWriteAsync()) return;
        var previous = _catchUpSnapshotWrite;
        await (_catchUpSnapshotWrite = WriteSnapshotAfter(previous));
    }

    async Task WriteSnapshotAfter(Task? previous)
    {
        if (previous is not null)
        {
            try
            {
                await previous;
            }
            catch (Exception error)
            {
                // The original caller observes its failure too. A newer snapshot may supersede it,
                // but must never overtake an abandoned write that could still land afterwards.
                logger.EventSequenceSnapshotNotPersisted(_eventSequenceKey, error);
            }
        }
        await EnsureIncarnationForWrite();
        try
        {
            await base.WriteStateAsync();
        }
        catch (OrleansException error) when (NamespaceFenceErrors.TryFind(error, out var fenceError))
        {
            // Orleans wraps every storage failure. Callers decide on the typed fence refusal, so it is surfaced as it was thrown.
            ExceptionDispatchInfo.Capture(fenceError).Throw();
        }

        _constraintIndexInitializationPending = false;
    }

    /// <summary>
    /// An unbound activation may open only a durably listed first incarnation before the provider fences its snapshot.
    /// The owner rechecks the listing and lifecycle in its serialized turn; a snapshot never uses creation admission.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task EnsureIncarnationForWrite()
    {
        if (!options.Value.Features.NamespaceIncarnations || State.ActivationIncarnation is not null) return;
        if (_eventSequenceKey.EventStore == EventStoreName.System && _eventSequenceKey.Namespace == EventStoreNamespaceName.Default && _eventSequenceId == EventSequenceId.System) return;
        if (storage.GetEventStore(_eventSequenceKey.EventStore) is not IHaveNamespaceIncarnations incarnations) return;
        if (await incarnations.NamespaceLifecycles.Get(_eventSequenceKey.Namespace) is not null) return;
        var canonical = await GrainFactory.GetGrain<INamespaces>(_eventSequenceKey.EventStore).GetCanonical(_eventSequenceKey.Namespace);
        if (canonical is not { } listed || !string.Equals(listed.Value, _eventSequenceKey.Namespace.Value, StringComparison.Ordinal)) return;
        var ownerKey = new NamespaceIncarnationKey(_eventSequenceKey.EventStore.Value, listed.Value);
        await GrainFactory.GetGrain<INamespaceIncarnation>(ownerKey.ToString()).TryOpenListedFirstIncarnation(listed);
    }

    async Task PersistCatchUpState(CancellationToken token)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250), ConstraintIndexTimeProvider);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, token);
        if (_catchUpSnapshotWrite is { } previous)
        {
            // Wait for completion, not success. Keep the predecessor chained so WriteSnapshotAfter
            // observes and logs its failure; the deadline below still applies to this attempt.
            await previous.WaitAsync(deadline.Token).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        }
        deadline.Token.ThrowIfCancellationRequested();
        var write = _catchUpSnapshotWrite = WriteStateAsync();
        try
        {
            await write.WaitAsync(deadline.Token);
        }
        finally
        {
            // Never let an abandoned clear land after a subsequent refusal barrier. Later
            // turns must observe this attempt's completion before issuing another snapshot.
            if (write.IsCompleted) _catchUpSnapshotWrite = null;
        }
    }

    async Task PersistCatchUpRefusal(IEnumerable<ConstraintName> names, CancellationToken token)
    {
        State.ConstraintIndexCatchUpRefusing = (State.ConstraintIndexCatchUpRefusing ?? []).Union(names).ToArray();
        await PersistCatchUpState(token);
    }

    async Task ClearCatchUpRefusal(CancellationToken token)
    {
        var previous = State.ConstraintIndexCatchUpRefusing;
        var rebuilding = previous?.Where(_rebuildingConstraintIndexes.ContainsKey).ToArray();
        State.ConstraintIndexCatchUpRefusing = rebuilding?.Length > 0 ? rebuilding : null;
        try
        {
            await PersistCatchUpState(token);
        }
        catch
        {
            State.ConstraintIndexCatchUpRefusing = previous;
            throw;
        }
    }

    async Task CompleteConstraintCatchUp(CancellationToken token)
    {
        if (_rebuildingConstraintIndexes.Count > 0) return;
        var boundary = State.ConstraintIndexCatchUpBelow;
        State.ConstraintIndexCatchUpBelow = null;
        try
        {
            await ClearCatchUpRefusal(token);
        }
        catch
        {
            State.ConstraintIndexCatchUpBelow = boundary;
            throw;
        }
        foreach (var name in _indexedDefinitions.Keys) _catchUpPoisonTracker.ForgetSettledBefore(name, boundary!);
        _metrics?.ConstraintIndexRepaired();
        _catchUpReplay = null;
        _catchUpTracking = false;
        _catchUpExcludedThrough = null;
        _catchUpExcluded.Clear();
        ResetConstraintCatchUpBackOff();
        CatchUpSlots.Complete(this);
    }

    async Task CompleteCatchUpMembers(CancellationToken token)
    {
        if (State.ConstraintIndexCatchUpRefusing?.Any() == true) await ClearCatchUpRefusal(token);
        foreach (var name in _catchUpScope)
        {
            _catchUpDefinitionNames.Remove(name);
            _catchUpPoisonTracker.ForgetSettledBefore(name, State.ConstraintIndexCatchUpBelow!);
        }
        ResetConstraintCatchUpBackOff();

        // The boundary stays persisted while deferred members remain, as for rebuilds.
    }
}
