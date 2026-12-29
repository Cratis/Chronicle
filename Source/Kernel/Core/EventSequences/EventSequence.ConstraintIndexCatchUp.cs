// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.ProtectedValues;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    readonly ConstraintIndexCatchUpKeys _catchUpExcluded = new();
    readonly HashSet<ConstraintName> _catchUpDefinitionNames = [];
    EventSequenceNumber? _catchUpExcludedThrough;
    ConstraintIndexReplay? _catchUpReplay;
    bool _catchUpBoundaryDirty;
    bool _catchUpTracking;
    ConstraintName[] _catchUpScope = [];
    ConstraintName[] _catchUpDeferred = [];

    /// <summary>
    /// Gets the retained exclusion count for memory-bound specifications.
    /// </summary>
    internal int ConstraintIndexCatchUpExcludedKeyCount => _catchUpExcluded.Count;

    ConstraintIndexCatchUpSlots CatchUpSlots => ConstraintIndexCatchUpSlots.For(storage, ConstraintIndexRepair.CatchUpSlots);

    /// <summary>
    /// Determines whether an independently scheduled catch-up turn has eligible work.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <returns>Whether a catch-up turn is due.</returns>
    internal bool ConstraintCatchUpDue(DateTimeOffset now)
    {
        if (State.ConstraintIndexCatchUpBelow is null || now < _nextConstraintCatchUpAttempt || _rebuildOwnsBoundary) return false;
        return HasEligibleCatchUpWork();
    }

    bool HasEligibleCatchUpWork() =>
        _catchUpReplay is not null || CatchUpScopeDefinitions(out _).Any() || !CatchUpDefinitions().Any();

    bool ShouldExcludeLiveKeys(EventSequenceNumber number) =>
        _catchUpTracking && State.ConstraintIndexCatchUpBelow is { } boundary && number >= boundary;

    bool CatchUpExclusionsIncomplete(int count) =>
        _catchUpBoundaryDirty || _catchUpExcludedThrough! < State.SequenceNumber || count >= 1000;

    void ExcludeLiveConstraintKeys(ConstraintValidationContext context, EventSequenceNumber number)
    {
        if (!ShouldExcludeLiveKeys(number)) return;
        foreach (var definition in CatchUpDefinitions())
        {
            _catchUpExcluded.Include(definition, context);
            if (_catchUpExcluded.Count < ConstraintIndexRepair.CatchUpExclusionLimit) continue;
            RaiseConstraintCatchUpBoundary();
            return;
        }
    }

    void RaiseConstraintCatchUpBoundary()
    {
        State.ConstraintIndexCatchUpBelow = State.SequenceNumber;
        _catchUpBoundaryDirty = true;

        // Invalidate synchronously on the live path. The next timer turn persists this boundary
        // before any catch-up write; a restart at the old persisted boundary rebuilds exclusions.
        _catchUpReplay?.RaiseCatchUpBoundary(State.SequenceNumber);
        _catchUpExcluded.Clear();
        _catchUpExcludedThrough = State.SequenceNumber;
    }

    async Task RunConstraintIndexCatchUpTurn(CancellationToken cancellationToken)
    {
        if (_rebuildOwnsBoundary) return;
        var slots = CatchUpSlots;
        if (!slots.TryEnter(this)) return;
        _catchUpTracking = true;
        var yield = false;
        using var timeout = new CancellationTokenSource(ConstraintIndexRepair.TimerTurnBudget - TimeSpan.FromMilliseconds(250), ConstraintIndexTimeProvider);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            if (_catchUpBoundaryDirty)
            {
                await PersistCatchUpState(budget.Token);
                _catchUpBoundaryDirty = false;
            }
            var count = await RebuildCatchUpExclusions(budget.Token);
            if (CatchUpExclusionsIncomplete(count)) return;
            yield = await ContinueCatchUpReplay(count, budget.Token);
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            // Reading progress is retained. A started group has independent per-write deadlines;
            // its persisted marker remains set if the write or its snapshot did not complete.
        }
        catch (Exception error)
        {
            BackOffConstraintCatchUp();
            yield = _constraintCatchUpFailures >= CatchUpFailuresBeforeYield;
            logger.ConstraintIndexRepairFailed(_eventSequenceKey, State.ConstraintIndexWatermark!, State.SequenceNumber, error);
        }
        finally
        {
            if (yield) YieldConstraintCatchUp(slots);
            slots.LeaveTurn(this, State.ConstraintIndexCatchUpRefusing?.Any() == true);
        }
    }

    async Task<bool> ContinueCatchUpReplay(int count, CancellationToken cancellationToken)
    {
        _catchUpReplay ??= CreateCatchUpReplay();
        var result = await _catchUpReplay.Continue(1000 - count, cancellationToken);
        if (CatchUpTurnFailed(result)) return _constraintCatchUpFailures >= CatchUpFailuresBeforeYield;
        if (_catchUpReplay.BlockedByPendingRepair) return true;
        ResetConstraintCatchUpBackOff();
        if (!result.IsCompleted) return false;
        if (_catchUpDeferred.Length == 0)
        {
            await CompleteConstraintCatchUp(cancellationToken);
            return false;
        }
        await CompleteCatchUpMembers(cancellationToken);
        return true;
    }

    void YieldConstraintCatchUp(ConstraintIndexCatchUpSlots slots)
    {
        var refusing = State.ConstraintIndexCatchUpRefusing?.Any() == true || _catchUpReplay?.CatchUp?.Refusing == true;
        if (refusing) return;

        // Durable progress (written keys, boundary) is kept. Readmission rebuilds exclusions from the boundary before any write.
        _catchUpReplay = null;
        _catchUpScope = [];
        _catchUpDeferred = [];
        _catchUpTracking = false;
        _catchUpExcluded.Clear();
        _catchUpExcludedThrough = State.ConstraintIndexCatchUpBelow;
        slots.Yield(this, false);
    }

    async Task<int> RebuildCatchUpExclusions(CancellationToken cancellationToken)
    {
        _catchUpExcludedThrough ??= State.ConstraintIndexCatchUpBelow;
        if (_catchUpExcludedThrough! >= State.SequenceNumber) return 0;
        var definitions = CatchUpDefinitions().ToArray();
        var types = ConstraintEventTypes.For(definitions);
        if (types.Length == 0)
        {
            _catchUpExcludedThrough = State.SequenceNumber;
            return 0;
        }
        var content = CatchUpContent();
        using var cursor = await EventSequenceStorage.GetFromSequenceNumber(_catchUpExcludedThrough!, eventTypes: types, cancellationToken: cancellationToken).WaitAsync(cancellationToken);
        var count = 0;
        while (await cursor.MoveNext().WaitAsync(cancellationToken))
        {
            foreach (var @event in cursor.Current)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (@event.Context.SequenceNumber >= State.SequenceNumber) break;
                if (count >= 1000) return count;
                if (Concepts.Branches.BranchProvenance.IsMirrored(@event.Context.Causation))
                {
                    // A rehearsal's copy of a production event claims in production's index, which the rehearsal checks as well.
                    _catchUpExcludedThrough = @event.Context.SequenceNumber.Next();
                    continue;
                }

                var context = await TryCreateCatchUpContext(content, @event, cancellationToken);
                _catchUpExcludedThrough = @event.Context.SequenceNumber.Next();
                count++;
                if (ExcludeCatchUpEvent(definitions, context, @event)) return count;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        _catchUpExcludedThrough = State.SequenceNumber;
        return count;
    }

    async Task<ConstraintValidationContext?> TryCreateCatchUpContext(StoredConstraintEventContent content, AppendedEvent @event, CancellationToken cancellationToken)
    {
        try
        {
            var (plaintext, blanked) = await content.Release(@event, cancellationToken);
            return new([], @event.Context.EventSourceId, @event.Context.EventType.Id, plaintext, @event.Context.EventSourceType, @event.Context.EventStreamType, @event.Context.EventStreamId) { BlankedPaths = blanked };
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && error is not ProtectedValueKeysUnavailable)
        {
            // The source and stream dimensions remain readable even when its values do not.
            // Excluding the whole source is conservative and lets unrelated history catch up.
            logger.ConstraintIndexRepairFailed(_eventSequenceKey, State.ConstraintIndexWatermark!, State.SequenceNumber, error);
            return null;
        }
    }

    bool ExcludeCatchUpEvent(UniqueConstraintDefinition[] definitions, ConstraintValidationContext? context, AppendedEvent @event)
    {
        // Returns true when the exclusion cap was reached and the catch-up boundary was raised.
        foreach (var definition in definitions)
        {
            if (context is null) _catchUpExcluded.IncludeSource(definition, @event.Context);
            else _catchUpExcluded.Include(definition, context);
            if (_catchUpExcluded.Count < ConstraintIndexRepair.CatchUpExclusionLimit) continue;
            RaiseConstraintCatchUpBoundary();
            return true;
        }

        return false;
    }

    ConstraintIndexReplay CreateCatchUpReplay()
    {
        var namespaceStorage = storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace);
        _catchUpSettledErrors = 0;
        var definitions = CatchUpScopeDefinitions(out _catchUpDeferred).ToArray();
        _catchUpScope = definitions.Select(definition => definition.Name).ToArray();
        return new(
            EventSequenceStorage,
            namespaceStorage.GetUniqueConstraintsStorage(_eventSequenceId),
            ClosedStreamsStorage,
            CatchUpContent(),
            constraintIndexReplayLogger ?? NullLogger<ConstraintIndexReplay>.Instance,
            definitions.Select(definition => new ConstraintIndexReplayScope(definition, EventSequenceNumber.First)),
            State.ConstraintIndexCatchUpBelow!,
            ConstraintIndexRepair.FoldKeyLimit)
        {
            ConstraintIndexTimeProvider = ConstraintIndexTimeProvider,
            AttemptTimeout = ConstraintIndexRepair.AttemptTimeout,
            StorageErrorClassifier = _storageErrorClassifier,
            SettledPoison = _catchUpPoisonTracker.Settled,
            CatchUp = new(
                difference => difference.Source is { } source && _catchUpExcluded.Contains(difference.Name, difference.ScopeKey, source, difference.Retained),
                _pendingConstraintIndexes.ContainsKey,
                PersistCatchUpRefusal,
                ClearCatchUpRefusal)
            {
                UnderRefusal = State.ConstraintIndexCatchUpRefusing?.Any() == true,
                Refusing = State.ConstraintIndexCatchUpRefusing?.Any() == true
            }
        };
    }

    /// <summary>
    /// Gets the currently registered definitions whose catch-up membership was fixed at activation.
    /// </summary>
    /// <remarks>
    /// Membership is not persisted; a later activation selects its own registered definitions.
    /// </remarks>
    /// <returns>The definitions eligible for this activation's historical catch-up.</returns>
    IEnumerable<UniqueConstraintDefinition> CatchUpDefinitions() => _indexedDefinitions.Values.OfType<UniqueConstraintDefinition>().Where(definition => _catchUpDefinitionNames.Contains(definition.Name) && !_rebuildingConstraintIndexes.ContainsKey(definition.Name));

    IEnumerable<UniqueConstraintDefinition> CatchUpScopeDefinitions(out ConstraintName[] deferred)
    {
        var definitions = CatchUpDefinitions().ToArray();
        deferred = State.ConstraintIndexCatchUpRefusing?.Any() == true
            ? []
            : definitions.Where(definition => _pendingConstraintIndexes.ContainsKey(definition.Name)).Select(definition => definition.Name).ToArray();
        var deferredNames = deferred.ToHashSet();
        return definitions.Where(definition => !deferredNames.Contains(definition.Name));
    }

    StoredConstraintEventContent CatchUpContent() => new(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, EventTypesStorage, jsonComplianceManagerProvider, expandoObjectConverter, schemaCache);
}
