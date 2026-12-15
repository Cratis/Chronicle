// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Defines a storage provider for working with observers.
/// </summary>
public interface IObserverStateStorage
{
    /// <summary>
    /// Gets an <see cref="IObservable{T}"/> for all instances of <see cref="ObserverState"/>.
    /// </summary>
    /// <returns>An observable of collection of <see cref="ObserverState"/>.</returns>
    ISubject<IEnumerable<ObserverState>> ObserveAll();

    /// <summary>
    /// Get the information for a specific observer.
    /// </summary>
    /// <param name="observerId">The <see cref="ObserverId"/> to get for.</param>
    /// <returns>The <see cref="ObserverState"/>, or <see cref="ObserverState.Empty"/> when no record exists.</returns>
    Task<ObserverState> Get(ObserverId observerId);

    /// <summary>
    /// Reads the snapshot and its revision together.
    /// </summary>
    /// <param name="observerId">The observer to read.</param>
    /// <returns>The snapshot and revision, or an empty snapshot with <see cref="ObserverStateRevision.Absent"/>.</returns>
    Task<VersionedObserverState> GetVersioned(ObserverId observerId);

    /// <summary>
    /// Get all observers.
    /// </summary>
    /// <returns>Collection of <see cref="ObserverState"/> holding all information about the observers.</returns>
    Task<IEnumerable<ObserverState>> GetAll();

    /// <summary>
    /// Read existing observer state without creating or migrating namespace storage.
    /// </summary>
    /// <returns>The observer states that already exist.</returns>
    Task<IEnumerable<ObserverState>> GetAllWithoutProvisioning() => GetAll();

    /// <summary>
    /// Gets the identifiers of retired observers among the submitted candidates without loading their state.
    /// </summary>
    /// <param name="observerIds">The candidate observer identifiers.</param>
    /// <returns>The identifiers of candidates whose alert disposition is retired.</returns>
    Task<IEnumerable<ObserverId>> GetRetired(IEnumerable<ObserverId> observerIds);

    /// <summary>
    /// Gets the identifiers of observers stored as disconnected among the submitted candidates without loading their state.
    /// </summary>
    /// <param name="observerIds">The candidate observer identifiers.</param>
    /// <returns>The identifiers of candidates whose stored running state is <see cref="ObserverRunningState.Disconnected"/>.</returns>
    Task<IEnumerable<ObserverId>> GetDisconnected(IEnumerable<ObserverId> observerIds);

    /// <summary>
    /// Save the state of an observer.
    /// </summary>
    /// <param name="state"><see cref="ObserverState"/> to save.</param>
    /// <param name="owner">The event sequence addressed by the writing activation.</param>
    /// <param name="expectedRevision">The revision read with the snapshot, or the revision returned by the last save.</param>
    /// <returns>The outcome; only a committed save returns a new revision.</returns>
    /// <remarks>
    /// Ownership and revision are checked atomically with the write. A missing owner counts as unowned.
    /// Absent means insert only; a collision is never replayed onto the winner. A missing record with any other
    /// expectation is a revision conflict and is never recreated. An inconclusive write throws
    /// <see cref="ObserverStateSaveOutcomeUnknown"/> and must not be retried blindly.
    /// Claiming ownership and recording timestamps do not change the revision. Delete discards it and a new
    /// record gets a fresh token. The revision is a snapshot compare-and-swap, not an ownership fence: an owner
    /// can change away and back, and a reclaim can precede a failed save. Older kernels bypass the comparison
    /// while preserving the token, so it is not authoritative in mixed-version clusters. Ownership admission
    /// and exclusion of older binaries are separate concerns (#5169 and #5226).
    /// </remarks>
    Task<ObserverStateSaveResult> Save(ObserverState state, EventSequenceId owner, ObserverStateRevision expectedRevision);

    /// <summary>
    /// Stamps ownership on an existing state record without creating one.
    /// </summary>
    /// <param name="observerId">The observer whose ownership changed.</param>
    /// <param name="owner">The event sequence that now owns the observer.</param>
    /// <returns>Awaitable task.</returns>
    Task ClaimOwnership(ObserverId observerId, EventSequenceId owner);

    /// <summary>
    /// Gets when the running state of an observer last changed.
    /// </summary>
    /// <param name="observerId">The <see cref="ObserverId"/> to get for.</param>
    /// <returns>The time of the last settled running-state change, or null when unknown or no record exists.</returns>
    /// <remarks>
    /// Kept outside <see cref="ObserverState"/> so the per-batch state copies do not carry it.
    /// </remarks>
    Task<DateTimeOffset?> GetRunningStateChangedAt(ObserverId observerId);

    /// <summary>
    /// Gets when the running state last changed for all observers with a known value.
    /// </summary>
    /// <returns>The known times keyed by observer; observers without a known value are absent.</returns>
    Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetRunningStatesChangedAt();

    /// <summary>
    /// Saves when the running state of an existing observer last changed.
    /// </summary>
    /// <param name="observerId">The observer whose running state changed.</param>
    /// <param name="runningStateChangedAt">The time of the change, or null to clear it.</param>
    /// <param name="owner">The event sequence addressed by the writing activation.</param>
    /// <returns>Whether an existing record was updated. False means no record exists or another sequence owns it.</returns>
    /// <remarks>
    /// Never creates a record and never changes any other field. The owner guard is the same as for <see cref="Save"/>:
    /// a record owned by another sequence is refused, an unowned legacy record is accepted.
    /// </remarks>
    Task<bool> SaveRunningStateChangedAt(ObserverId observerId, DateTimeOffset? runningStateChangedAt, EventSequenceId owner);

    /// <summary>
    /// Saves when a client last held a subscription to an existing observer.
    /// </summary>
    /// <param name="observerId">The observer a client subscribed to.</param>
    /// <param name="lastSeenAt">The time a client was last seen holding the subscription.</param>
    /// <param name="owner">The event sequence addressed by the writing activation.</param>
    /// <returns>Whether an existing record was updated. False means no record exists or another sequence owns it.</returns>
    /// <remarks>
    /// Never creates a record and never changes any other field, and <see cref="Save"/> never clears it. The owner guard
    /// is the same as for <see cref="SaveRunningStateChangedAt"/>.
    /// </remarks>
    Task<bool> SaveLastSeenAt(ObserverId observerId, DateTimeOffset lastSeenAt, EventSequenceId owner);

    /// <summary>
    /// Gets the time a client was last seen holding a subscription to each of the given observers, starting the
    /// clock for the ones that have no recorded time.
    /// </summary>
    /// <param name="observerIds">The observers to look up.</param>
    /// <param name="startedAt">The time to record for an existing observer that has no last-seen time yet.</param>
    /// <returns>The last-seen time of every given observer that has a state record. An observer without a record is absent.</returns>
    /// <remarks>
    /// Recording the start is atomic and only ever fills an absent value, so two callers racing, or the same caller twice,
    /// leave the earliest recorded time in place.
    /// </remarks>
    Task<IReadOnlyDictionary<ObserverId, DateTimeOffset>> GetLastSeenAt(IEnumerable<ObserverId> observerIds, DateTimeOffset startedAt);

    /// <summary>
    /// Gets the durable subscription of every observer owned by an event sequence that has recorded one.
    /// </summary>
    /// <param name="owner">The event sequence that owns the observers.</param>
    /// <returns>The durable subscription by observer. An observer with none recorded is absent.</returns>
    /// <remarks>
    /// Reads only the recorded subscriptions, never the observers' failures or counts, so it is cheap enough to run
    /// periodically for every namespace. An observer whose state has no owner is not returned.
    /// </remarks>
    Task<IReadOnlyDictionary<ObserverId, ObserverDurableSubscription>> GetDurableSubscriptions(EventSequenceId owner);

    /// <summary>
    /// Gets the persisted cursor - the next <see cref="EventSequenceNumber"/> the observer expects to handle - of every observer
    /// owned by an event sequence that has recorded a durable subscription.
    /// </summary>
    /// <param name="owner">The <see cref="EventSequenceId"/> that owns the observers.</param>
    /// <returns>The cursors by observer; an observer without a recorded subscription is not returned.</returns>
    /// <remarks>
    /// Reads nothing but the cursors, so the dormant safety net (decision 0034) can compare every observer of an event
    /// sequence with the tail in one read instead of activating each of them. The persisted cursor can lag behind the
    /// observer's own, never run ahead of it, so a comparison made with it errs toward waking.
    /// </remarks>
    Task<IReadOnlyDictionary<ObserverId, EventSequenceNumber>> GetNextEventSequenceNumbers(EventSequenceId owner);

    /// <summary>
    /// Delete the state of an observer.
    /// </summary>
    /// <param name="observerId">The <see cref="ObserverId"/> to delete the state for.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Deleting the state of an observer that has none is not an error - removal has to be safe to repeat after a
    /// partial failure, and the caller's intent is satisfied either way.
    /// </remarks>
    Task Delete(ObserverId observerId);

    /// <summary>
    /// Rename an observer by its current identifier.
    /// </summary>
    /// <param name="currentId">The current <see cref="ObserverId"/>.</param>
    /// <param name="newId">The new <see cref="ObserverId"/>.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The caller must quiesce both identifiers against concurrent mutations before moving the record.
    /// The existing revision moves with the snapshot.
    /// </remarks>
    Task Rename(ObserverId currentId, ObserverId newId);
}
