// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences;

/// <content>
/// Appending to an event sequence of a rehearsal or branch.
/// </content>
/// <remarks>
/// A rehearsal or branch is addressed as a namespace of its own (see <see cref="BranchScope"/>), so the event sequence
/// keeps its events apart from its origin. Before every write the branch catalog confirms the rehearsal or branch can be
/// written to: a rehearsal is registered on first use, a branch must be open and writable, and the write renews its
/// lease. The event log of a branch numbers its events after the fork point, so the branch reads as one sequence: the
/// origin up to the fork, then the branch. Concurrency is validated against the origin when the rehearsal or branch has
/// no matching events of its own: the origin as it is now for a rehearsal, as it was at the fork for a branch.
/// The first admission records the sequence durably so a merge can discover it even if the catalog loses its confirmations.
/// </remarks>
public partial class EventSequence
{
    /// <summary>
    /// How long a confirmation from the branch catalog is reused. One append passes several write checks, and a lease is
    /// renewed in tenths of its duration, so asking once per append is enough.
    /// </summary>
    static readonly TimeSpan _branchConfirmationReuse = TimeSpan.FromSeconds(1);
    static readonly AsyncLocal<EventSequenceState?> _registeringBranchSequence = new();

    bool _branchSequenceRecorded;
    BranchScope? _branchScope;
    BranchDescriptor? _branch;
    ConcurrencyOrigin? _concurrencyOrigin;
    DateTimeOffset _branchConfirmed = DateTimeOffset.MinValue;

    /// <summary>
    /// Gets the <see cref="ConcurrencyOrigin"/> of the rehearsal or branch the event sequence belongs to, if any.
    /// </summary>
    ConcurrencyOrigin? BranchConcurrencyOrigin => _branchScope is null || _branch is null
        ? null
        : _concurrencyOrigin ??= new(
            storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_branchScope.OriginNamespace).GetEventSequence(_eventSequenceId),
            _branch.IsRehearsal ? null : ForkPointOfThisSequence());

    /// <summary>
    /// Checks whether this save is the discovery row required before a branch sequence can be admitted.
    /// </summary>
    /// <param name="state">The state being saved by the provider.</param>
    /// <returns>True only for the registration save of this state.</returns>
    internal static bool IsBranchSequenceRegistration(EventSequenceState state) => ReferenceEquals(_registeringBranchSequence.Value, state);

    /// <summary>
    /// Carries the durability requirement into the in-process storage call without changing the grain or storage contracts.
    /// </summary>
    /// <param name="state">The branch sequence state to register.</param>
    /// <param name="save">The state write.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task SaveBranchSequenceRegistration(EventSequenceState state, Func<Task> save)
    {
        var previous = _registeringBranchSequence.Value;
        _registeringBranchSequence.Value = state;
        try
        {
            await save();
        }
        finally
        {
            _registeringBranchSequence.Value = previous;
        }
    }

    Task<bool> MayAppendAsync() =>
        // The system sequence holds the kernel's own bookkeeping, which must keep working.
        BranchScope.IsScoped(_eventSequenceKey.Namespace) && _eventSequenceId != EventSequenceId.System
            ? MayAppendInBranchAsync()
            : MayWriteAsync();

    async Task<bool> MayAppendInBranchAsync()
    {
        var scope = _branchScope ??= BranchScope.FromNamespace(_eventSequenceKey.Namespace)!;
        BranchRules.EnsureBranched(_eventSequenceId, scope);
        var now = _timeProvider.GetUtcNow();
        if (_branch is not null && now - _branchConfirmed < _branchConfirmationReuse)
        {
            return true;
        }

        var catalog = GrainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(_eventSequenceKey.EventStore, scope.Namespace));
        if (!_branchSequenceRecorded)
        {
            // This check can prepare a rehearsal but does not admit the sequence to write yet.
            await catalog.EnsureWritable(scope);
        }

        if (!await MayWriteAsync()) return false;

        if (!_branchSequenceRecorded)
        {
            await EnsureNamespaceForAppend();
            await SaveBranchSequenceRegistration(State, WriteStateAsync);
            _branchSequenceRecorded = true;
        }

        // A merge can take the fence while the row is being saved. Only the tracked check grants admission.
        _branch = await catalog.EnsureWritable(scope, _eventSequenceId);
        _branchConfirmed = now;
        AdvancePastForkPoint();
        return true;
    }

    void AdvancePastForkPoint()
    {
        var forkPoint = ForkPointOfThisSequence();
        if (forkPoint.IsActualValue && State.SequenceNumber.Value <= forkPoint.Value)
        {
            State.SequenceNumber = forkPoint.Next();
        }
    }

    /// <summary>
    /// Get the watermark for events appended now: the tail of the origin's event sequence as the rehearsal or branch
    /// sees it - the current tail for a rehearsal, the fork point for the event log of a branch.
    /// </summary>
    /// <returns>The watermark, or null outside a rehearsal or branch.</returns>
    /// <remarks>
    /// The event log of a rehearsal first copies every event production has now (see <see cref="RehearsalMirroring"/>),
    /// so the events appended next are numbered after them, and the tail it copied up to is their watermark.
    /// </remarks>
    async Task<Concepts.Events.EventSequenceNumber?> BranchWatermark()
    {
        if (_branchScope is null || _branch is null || _eventSequenceId == EventSequenceId.System)
        {
            return null;
        }

        var forkPoint = ForkPointOfThisSequence();
        if (forkPoint.IsActualValue)
        {
            return forkPoint;
        }

        if (MirrorsOrigin)
        {
            return await MirrorOriginForAppend();
        }

        return await storage
            .GetEventStore(_eventSequenceKey.EventStore)
            .GetNamespace(_branchScope.OriginNamespace)
            .GetEventSequence(_eventSequenceId)
            .GetTailSequenceNumber();
    }

    /// <summary>
    /// Add the watermark to the causation of an event appended in a rehearsal or branch.
    /// </summary>
    /// <param name="causation">The causation of the event.</param>
    /// <param name="watermark">The watermark from <see cref="BranchWatermark"/>, or null outside a rehearsal or branch.</param>
    /// <returns>The causation, with the watermark last.</returns>
    IEnumerable<Concepts.Auditing.Causation> WithBranchProvenance(IEnumerable<Concepts.Auditing.Causation> causation, Concepts.Events.EventSequenceNumber? watermark)
    {
        // Only this sequence says which branch an event is appended in: a recorded one that arrives with the causation -
        // from a merge out of a branch, or from a caller - is not this event's.
        var kept = causation.Where(_ => _.Type != BranchProvenance.Append && (watermark is null || _.Type != BranchProvenance.Watermark));
        if (watermark is null)
        {
            return causation.Any(_ => _.Type == BranchProvenance.Append) ? [.. kept] : causation;
        }

        var now = _timeProvider.GetUtcNow();
        return _branch is { IsRehearsal: false } branch
            ? [.. kept, BranchProvenance.ForWatermark(watermark, now), BranchProvenance.ForAppend(new(branch.Name, branch.Id), now)]
            : [.. kept, BranchProvenance.ForWatermark(watermark, now)];
    }

    /// <summary>
    /// Gets the fork point of this event sequence in a branch. The snapshot is taken of the event log; every other event
    /// sequence of a branch starts empty.
    /// </summary>
    /// <returns>The fork point, or <see cref="Concepts.Events.EventSequenceNumber.Unavailable"/> when there is none.</returns>
    Concepts.Events.EventSequenceNumber ForkPointOfThisSequence() =>
        _branch is { IsRehearsal: false } && _eventSequenceId.IsEventLog
            ? _branch.ForkPoint
            : Concepts.Events.EventSequenceNumber.Unavailable;
}
