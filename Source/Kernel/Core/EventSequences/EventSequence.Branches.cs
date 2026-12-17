// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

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
/// </remarks>
public partial class EventSequence
{
    /// <summary>
    /// How long a confirmation from the branch catalog is reused. One append passes several write checks, and a lease is
    /// renewed in tenths of its duration, so asking once per append is enough.
    /// </summary>
    static readonly TimeSpan _branchConfirmationReuse = TimeSpan.FromSeconds(1);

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
    /// Check that the event sequence may be appended to: it must not be reserved and, in a rehearsal or branch, the branch
    /// catalog must allow writing.
    /// </summary>
    /// <returns>True when the append may proceed; false when the event sequence name is reserved.</returns>
    async Task<bool> MayAppendAsync()
    {
        await EnsureBranchWritable();
        return await MayWriteAsync();
    }

    /// <summary>
    /// Ensure the rehearsal or branch the event sequence belongs to can be written to.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidBranchScope">The namespace carries the branch separator but addresses no rehearsal or branch.</exception>
    /// <exception cref="EventSequenceIsNotBranched">The event sequence stays on main.</exception>
    async Task EnsureBranchWritable()
    {
        // The system sequence of a rehearsal or branch holds the kernel's own bookkeeping, which must keep working.
        if (!BranchScope.IsScoped(_eventSequenceKey.Namespace) || _eventSequenceId == EventSequenceId.System)
        {
            return;
        }

        var scope = _branchScope ??= BranchScope.FromNamespace(_eventSequenceKey.Namespace)!;
        BranchRules.EnsureBranched(_eventSequenceId, scope);
        var now = _timeProvider.GetUtcNow();
        if (_branch is not null && now - _branchConfirmed < _branchConfirmationReuse)
        {
            return;
        }

        var catalog = GrainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(_eventSequenceKey.EventStore, scope.Namespace));
        _branch = await catalog.EnsureWritable(scope, _eventSequenceId);
        _branchConfirmed = now;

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
