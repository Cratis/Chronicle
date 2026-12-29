// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Supervision;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Defines an observer in the system.
/// </summary>
/// <remarks>
/// The observer is implemented as a state machine internally, but that is an implementation concern and
/// deliberately not part of this grain contract - state transitions are driven from within the observer
/// implementation, never across a grain reference.
/// </remarks>
[Version(20)]
public interface IObserver : IGrainWithStringKey
{
    /// <summary>
    /// Ensure the observer existence.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Interleaved because it does nothing - its whole purpose is to force activation, so there is no
    /// state for non-reentrancy to protect. Without this it queued behind whatever the observer was
    /// already doing, and the startup task fans one of these out across every reducer and reactor at
    /// once: a single slow Subscribe put the whole fan-out past Orleans' response timeout and took the
    /// silo down with it.
    /// </remarks>
    [AlwaysInterleave]
    Task Ensure();

    /// <summary>
    /// Runs the watchdog of the observer: the periodic checks that recover it when it is stuck, release it when idle or
    /// dormant, and drop clients that are gone.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Called by the <see cref="ISiloSupervisor"/> of the silo hosting the observer when the watchdog is due. It is
    /// not interleaved, the same as the grain timer it replaces, so it never runs in the middle of another turn.
    /// </remarks>
    Task CheckHealth();

    /// <summary>
    /// Verifies that the appended-events queue still holds the live subscription of the observer, and re-routes the
    /// observer when it does not.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Called by the <see cref="ISiloSupervisor"/> in the window after a silo has left the cluster.
    /// </remarks>
    Task VerifyLiveSubscriptionAfterDeparture();

    /// <summary>
    /// Get the state from the observer.
    /// </summary>
    /// <returns>The <see cref="ObserverState"/>.</returns>
    [AlwaysInterleave]
    Task<ObserverState> GetState();

    /// <summary>
    /// Get the definition, state, subscription flag and running state change time as one snapshot.
    /// </summary>
    /// <returns>The <see cref="ObserverInformationSnapshot"/>.</returns>
    /// <remarks>
    /// All values are read in a single grain turn, so they are mutually consistent, unlike separate calls to
    /// <see cref="GetState"/> and <see cref="IsSubscribed"/>.
    /// </remarks>
    [AlwaysInterleave]
    Task<ObserverInformationSnapshot> GetInformation();

    /// <summary>
    /// Set the handled stats for the observer.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The last handled event sequence number.</param>
    /// <returns>Awaitable task.</returns>
    Task SetHandledStats(EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Report a batch of successfully handled events for a partition as counts broken down by event type.
    /// Increments both the aggregate and per-event-type handled event counts, as well as
    /// the per-partition breakdown used to subtract counts when a partition is replayed.
    /// </summary>
    /// <param name="partition">The <see cref="Key"/> of the partition that handled the events.</param>
    /// <param name="countsPerEventType">The number of successfully handled events, broken down by <see cref="EventTypeId"/>.</param>
    /// <param name="reportedBy">The <see cref="JobStepId"/> of the job step reporting the counts.</param>
    /// <param name="handledUpTo">The <see cref="EventSequenceNumber"/> of the last event the counts cover.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// <para>
    /// Only the counts are needed to maintain the observer's handled-event statistics, so callers pass those
    /// rather than the full <see cref="AppendedEvent"/> payloads. On the replay path this avoids shipping the
    /// decrypted events across the grain boundary a second time when the observer only reads their type ids.
    /// </para>
    /// <para>
    /// With write coalescing on, the call only merges the counts in memory, so a catch-up over many partitions does not
    /// queue one storage write per step behind the observer's other turns past the response timeout. It does not
    /// interleave: with write coalescing turned off it writes through, and that write must not overlap another turn's
    /// state changes.
    /// A report is identified by <paramref name="reportedBy"/>, <paramref name="partition"/> and <paramref name="handledUpTo"/>, so a step can send it
    /// again after a timeout without the counts being taken twice.
    /// </para>
    /// </remarks>
    Task ReportHandledEvents(Key partition, IReadOnlyDictionary<EventTypeId, EventCount> countsPerEventType, JobStepId reportedBy, EventSequenceNumber handledUpTo);

    /// <summary>
    /// Reports one page of replay handled counts, retaining each partition's deduplication identity.
    /// </summary>
    /// <param name="reportedBy">The reporting job step.</param>
    /// <param name="reports">The counts and last handled sequence number for each partition.</param>
    /// <returns>Awaitable task.</returns>
    Task ReportHandledEventsBatch(JobStepId reportedBy, IReadOnlyList<Jobs.HandledEventsReport> reports);

    /// <summary>
    /// Tells the observer which live deliveries its queue discarded when it sent the observer to catch-up.
    /// </summary>
    /// <remarks>
    /// The discarded events never reach the observer, so it cannot notice the gap itself. Without this call a catch-up job of
    /// another partition could report a later event first and move the observer's cursor past them. The observer holds its
    /// cursor at or before each range and repairs it as a missed delivery.
    /// </remarks>
    /// <param name="discarded">The discarded range of each affected partition.</param>
    /// <returns>Awaitable task.</returns>
    Task LiveDeliveriesDiscarded(IReadOnlyList<DiscardedLiveDelivery> discarded);

    /// <summary>
    /// Get the subscription for the observer.
    /// </summary>
    /// <returns>Tbe <see cref="ObserverSubscription"/>.</returns>
    [AlwaysInterleave]
    Task<ObserverSubscription> GetSubscription();

    /// <summary>
    /// Gets active abandoned-delivery fences independently of failure state.
    /// </summary>
    /// <returns>The current fences.</returns>
    [AlwaysInterleave]
    Task<IEnumerable<DeliveryFence>> GetDeliveryFences();

    /// <summary>
    /// Releases the exact version whose original targets have drained.
    /// </summary>
    /// <param name="partition">The partition.</param>
    /// <param name="releaseBy">The captured fence deadline.</param>
    /// <returns>A task representing the release.</returns>
    [AlwaysInterleave]
    Task ReleaseDeliveryFence(Key partition, DateTimeOffset releaseBy);

    /// <summary>
    /// Checks whether a subscription is installed.
    /// </summary>
    /// <returns>True if a subscription is installed, including while its setup is in progress.</returns>
    [AlwaysInterleave]
    Task<bool> IsSubscribed();

    /// <summary>
    /// Checks whether a subscription is installed and its setup completed successfully.
    /// </summary>
    /// <returns>True if setup completed, including while healthy catch-up is pending; false if missing, in progress or failed.</returns>
    [AlwaysInterleave]
    Task<bool> IsSubscriptionEstablished();

    /// <summary>
    /// Get the event types that the observer is observing.
    /// </summary>
    /// <returns>Collection of <see cref="EventType"/>.</returns>
    [AlwaysInterleave]
    Task<EventTypeSet> GetEventTypes();

    /// <summary>
    /// Subscribe to observer.
    /// </summary>
    /// <typeparam name="TObserverSubscriber">Type of <see cref="IObserverSubscriber"/> to subscribe.</typeparam>
    /// <param name="type"><see cref="ObserverType"/>.</param>
    /// <param name="eventTypes">Collection of <see cref="EventType">event types</see> to subscribe to.</param>
    /// <param name="siloAddress"><see cref="SiloAddress"/> the subscriber is connected to.</param>
    /// <param name="subscriberArgs">Optional arguments associated with the subscription.</param>
    /// <param name="isReplayable">Whether the observer supports replay scenarios. Defaults to true.</param>
    /// <param name="filters">Optional <see cref="ObserverFilters"/> to apply when observing events.</param>
    /// <param name="reactivateRetired">Whether explicit registration may start a fresh lifecycle for a retired observer. Automatic recovery must pass false.</param>
    /// <param name="automatic">Whether this subscription is automatic reconciliation, which updates the subscription without ending quarantine.</param>
    /// <returns>Awaitable task.</returns>
    Task Subscribe<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs = default,
        bool isReplayable = true,
        ObserverFilters? filters = default,
        bool reactivateRetired = true,
        bool automatic = false)
        where TObserverSubscriber : IObserverSubscriber;

    /// <summary>
    /// Subscribes with an explicit generation delivery policy without changing the legacy grain method.
    /// </summary>
    /// <typeparam name="TObserverSubscriber">The subscriber type.</typeparam>
    /// <param name="type">The observer type.</param>
    /// <param name="eventTypes">The subscribed event types.</param>
    /// <param name="siloAddress">The subscriber's silo.</param>
    /// <param name="generationDelivery">The generation delivery policy.</param>
    /// <param name="subscriberArgs">The subscriber arguments.</param>
    /// <param name="isReplayable">Whether the observer supports replay.</param>
    /// <param name="filters">The observation filters.</param>
    /// <param name="reactivateRetired">Whether retired observers may reactivate.</param>
    /// <param name="automatic">Whether registration is automatic.</param>
    /// <returns>Awaitable task.</returns>
    Task SubscribeWithGenerationDelivery<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        EventGenerationDelivery generationDelivery,
        object? subscriberArgs = default,
        bool isReplayable = true,
        ObserverFilters? filters = default,
        bool reactivateRetired = true,
        bool automatic = false)
        where TObserverSubscriber : IObserverSubscriber =>
        generationDelivery == EventGenerationDelivery.Compatibility
            ? Subscribe<TObserverSubscriber>(type, eventTypes, siloAddress, subscriberArgs, isReplayable, filters, reactivateRetired, automatic)
            : Task.FromException(new EventGenerationDeliveryNotSupported());

    /// <summary>
    /// Subscribe a kernel observer additively, retaining the highest generation of every already subscribed type.
    /// </summary>
    /// <typeparam name="TObserverSubscriber">The kernel-owned subscriber type.</typeparam>
    /// <param name="type">The observer type.</param>
    /// <param name="eventTypes">The event types to observe.</param>
    /// <param name="siloAddress">The subscriber's silo address.</param>
    /// <param name="subscriberArgs">Optional subscriber arguments.</param>
    /// <param name="isReplayable">Whether the observer supports replay.</param>
    /// <param name="filters">Optional event filters.</param>
    /// <returns>The effective merged event types from this non-interleaved grain request. Retired or sealed observers are left unchanged.</returns>
    Task<EventTypeSet> SubscribeAdditively<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs = default,
        bool isReplayable = true,
        ObserverFilters? filters = default)
        where TObserverSubscriber : IObserverSubscriber;

    /// <summary>
    /// Check whether a kernel subscription is missing, has failed setup, or observes a different event-type set.
    /// </summary>
    /// <remarks>
    /// This interleaved, read-only hint avoids unnecessary definition writes. Recovery must recheck in its own
    /// serialized request because setup or quarantine can change before it runs. Retired or sealed observers never need recovery.
    /// </remarks>
    /// <param name="eventTypes">The expected event types.</param>
    /// <returns>Whether subscription recovery may be needed.</returns>
    [AlwaysInterleave]
    Task<bool> NeedsSubscriptionRecovery(EventTypeSet eventTypes);

    /// <summary>
    /// Recover a missing, failed, or outdated explicitly typed kernel subscription without releasing quarantine or resetting progress.
    /// </summary>
    /// <remarks>
    /// The decision and recovery run in one non-interleaved grain request. A subscribed observer is retried after
    /// setup has failed and left it stalled, or after healthy setup if its event types have changed. Recovery
    /// waits for any running setup request before making this decision. Retired or sealed observers are left unchanged.
    /// This kernel-only operation is not exposed through the client contracts.
    /// </remarks>
    /// <typeparam name="TObserverSubscriber">The kernel-owned subscriber type.</typeparam>
    /// <param name="type">The observer type.</param>
    /// <param name="eventTypes">The event types to observe.</param>
    /// <param name="siloAddress">The subscriber's silo address.</param>
    /// <param name="subscriberArgs">Optional subscriber arguments.</param>
    /// <param name="isReplayable">Whether the observer supports replay.</param>
    /// <param name="filters">Optional event filters.</param>
    /// <returns>The effective event types, including registrations merged in this grain request.</returns>
    Task<EventTypeSet> RecoverStalledSubscription<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        object? subscriberArgs = default,
        bool isReplayable = true,
        ObserverFilters? filters = default)
        where TObserverSubscriber : IObserverSubscriber;

    /// <summary>
    /// Checks whether this activation knows a client, as a subscription target or as a superseded registration.
    /// </summary>
    /// <remarks>
    /// An interleaved, read-only membership hint, not proof that subscription setup succeeded. A new activation can
    /// restore durable targets before the client registration checks it.
    /// </remarks>
    /// <param name="connectionId">The <see cref="ConnectionId"/> of the client.</param>
    /// <returns>True if the client is known; otherwise false.</returns>
    [AlwaysInterleave]
    Task<bool> KnowsClient(ConnectionId connectionId);

    /// <summary>
    /// Checks whether a client is a target of this activation's subscription, which <see cref="KnowsClient"/> also
    /// answers true for a superseded registration.
    /// </summary>
    /// <remarks>
    /// An interleaved, read-only hint for the grain holding a client registration. A superseded registration is not a
    /// target: it receives nothing until the client that replaced it leaves and it is promoted, and a failed promotion
    /// leaves it unsubscribed, so its keeper keeps checking it as not confirmed.
    /// </remarks>
    /// <param name="connectionId">The <see cref="ConnectionId"/> of the client.</param>
    /// <returns>True if the client is a subscription target; otherwise false.</returns>
    [AlwaysInterleave]
    Task<bool> IsClientTarget(ConnectionId connectionId);

    /// <summary>
    /// Restore a connected client's missing subscription or retry its failed setup.
    /// </summary>
    /// <remarks>
    /// An activation may restore durable targets itself. Otherwise the surviving client registration calls this to
    /// put its target back, or to retry setup that failed after installing the target. Established subscriptions and
    /// superseded-only registrations are left alone. It does nothing if the observer is sealed, retired or quarantined,
    /// operator-cleared recovery is still owed, or the namespace no longer exists. Like <see cref="ReconcileSubscription"/>,
    /// it never ends quarantine or resets live progress.
    /// </remarks>
    /// <typeparam name="TObserverSubscriber">The client-owned subscriber type.</typeparam>
    /// <param name="type">The observer type.</param>
    /// <param name="eventTypes">The event types the client registered.</param>
    /// <param name="siloAddress">The silo address of the client's connection.</param>
    /// <param name="connectedClient">The client to restore.</param>
    /// <param name="isReplayable">Whether the observer supports replay.</param>
    /// <param name="filters">Optional event filters.</param>
    /// <param name="generationDelivery">The generation delivery policy.</param>
    /// <returns>Awaitable task.</returns>
    Task RestoreClientSubscription<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        ConnectedClient connectedClient,
        bool isReplayable = true,
        ObserverFilters? filters = default,
        EventGenerationDelivery generationDelivery = EventGenerationDelivery.Compatibility)
        where TObserverSubscriber : IObserverSubscriber;

    /// <summary>
    /// Reconcile a kernel subscription in a serialized request without ending quarantine or resetting live progress.
    /// </summary>
    /// <remarks>
    /// Replaces membership with the exact supplied pins and delivery policy, or preserves wildcard future-type
    /// coverage. Sealed, retired, quarantined observers and recovery still owed after operator clearance are left
    /// unchanged. Eligibility is rechecked after awaited setup before installation and recovery.
    /// This kernel-only operation is not exposed through client contracts.
    /// </remarks>
    /// <typeparam name="TObserverSubscriber">The kernel-owned subscriber type.</typeparam>
    /// <param name="type">The observer type.</param>
    /// <param name="eventTypes">The exact replacement event types and generation pins.</param>
    /// <param name="siloAddress">The subscriber's silo address.</param>
    /// <param name="subscribesToAllEvents">Whether to observe all current and future types instead of a fixed set.</param>
    /// <param name="generationDelivery">The generation delivery policy.</param>
    /// <param name="subscriberArgs">Optional subscriber arguments.</param>
    /// <param name="isReplayable">Whether the observer supports replay.</param>
    /// <param name="filters">Optional event filters.</param>
    /// <returns>Awaitable task.</returns>
    Task ReconcileSubscription<TObserverSubscriber>(
        ObserverType type,
        EventTypeSet eventTypes,
        SiloAddress siloAddress,
        bool subscribesToAllEvents,
        EventGenerationDelivery generationDelivery = EventGenerationDelivery.Compatibility,
        object? subscriberArgs = default,
        bool isReplayable = true,
        ObserverFilters? filters = default)
        where TObserverSubscriber : IObserverSubscriber;

    /// <summary>
    /// Subscribe to all event types in the observer, respecting retirement during automatic recovery.
    /// </summary>
    /// <typeparam name="TObserverSubscriber">Type of <see cref="IObserverSubscriber"/> to subscribe.</typeparam>
    /// <param name="type"><see cref="ObserverType"/>.</param>
    /// <param name="siloAddress"><see cref="SiloAddress"/> the subscriber is connected to.</param>
    /// <param name="subscriberArgs">Optional arguments associated with the subscription.</param>
    /// <param name="isReplayable">Whether the observer supports replay scenarios. Defaults to true.</param>
    /// <param name="reactivateRetired">Whether explicit registration may start a fresh lifecycle for a retired observer. Automatic recovery must pass false.</param>
    /// <returns>Awaitable task. A retired observer is left unsubscribed during automatic recovery.</returns>
    Task SubscribeToAllEvents<TObserverSubscriber>(
        ObserverType type,
        SiloAddress siloAddress,
        object? subscriberArgs = default,
        bool isReplayable = true,
        bool reactivateRetired = true)
        where TObserverSubscriber : IObserverSubscriber;

    /// <summary>
    /// Unsubscribe from the observer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Unsubscribe();

    /// <summary>
    /// Unsubscribe from the observer only if the current subscription was made by the given client.
    /// </summary>
    /// <remarks>
    /// This is an atomic check-and-unsubscribe operation. When a client reconnects, the old client's
    /// stream cleanup races against the new client's <c language="csharp">Subscribe</c> call: if the new client has
    /// already replaced the subscription, the old client's <c language="csharp">Unsubscribe</c> must be a no-op.
    /// Doing the check inside the grain prevents the TOCTOU race where the subscription is read
    /// (still owned by the old client), then replaced by the new client, then unsubscribed by the
    /// old client — destroying the new subscription.
    /// </remarks>
    /// <param name="connectionId">The <see cref="ConnectionId"/> of the client that owns the
    /// subscription it expects to unsubscribe.</param>
    /// <returns>Awaitable task.</returns>
    Task UnsubscribeIfMatchesClient(ConnectionId connectionId);

    /// <summary>
    /// Unsubscribe only if the installation read by the caller is still subscribed.
    /// </summary>
    /// <param name="expected">The installation identifier returned by <see cref="GetSubscription"/>.</param>
    /// <returns>True if the observer unsubscribed; otherwise false.</returns>
    Task<bool> UnsubscribeIfInstallation(SubscriptionInstallationId expected);

    /// <summary>
    /// Rewind the observer.
    /// </summary>
    /// <returns>The <see cref="JobId"/> of the replay job that was started or resumed, or <see cref="JobId.NotSet"/> if the observer is not replayable or not in a state it can replay from (disconnected, quarantined).</returns>
    Task<JobId> Replay();

    /// <summary>
    /// Rewind the observer now, or when it can if a projection or reducer cannot start a replay at the moment.
    /// </summary>
    /// <returns>The <see cref="ReplayRequestOutcome"/> of the request.</returns>
    Task<ReplayRequestOutcome> RequestReplay();

    /// <summary>
    /// Rewind the observer for a definition change, once it is subscribed for the changed definition.
    /// </summary>
    /// <remarks>
    /// Checks in the observer's own turn that the subscription matches the request, then starts a replay stamped with the
    /// change, or returns the replay already stamped with it. A replay started for another or no change is stopped and replaced.
    /// </remarks>
    /// <param name="request">The <see cref="DefinitionChangeReplayRequest"/> with the change and the expected subscription.</param>
    /// <returns>The <see cref="DefinitionChangeReplay"/> describing what happened.</returns>
    Task<DefinitionChangeReplay> ReplayForDefinitionChange(DefinitionChangeReplayRequest request);

    /// <summary>
    /// Rewind the observer for a specific partition.
    /// </summary>
    /// <param name="partition">The partition to rewind.</param>
    /// <returns>Awaitable task.</returns>
    Task ReplayPartition(Key partition);

    /// <summary>
    /// Replays selected event types for a specific partition without rebuilding unaffected contributions.
    /// </summary>
    /// <param name="partition">The partition to replay.</param>
    /// <param name="eventTypes">The affected event types to apply.</param>
    /// <returns>Awaitable task.</returns>
    Task ReplayPartition(Key partition, EventTypeSet eventTypes);

    /// <summary>
    /// Rewind the observer for a specific partition to a specific sequence number.
    /// </summary>
    /// <param name="partition">The partition to rewind.</param>
    /// <param name="sequenceNumber"><see cref="EventSequenceNumber"/> to rewind to.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// With an end beyond the observer's cursor, a retry of a failed replay may not keep the boundary to the live events that were held back.
    /// </remarks>
    Task ReplayPartitionTo(Key partition, EventSequenceNumber sequenceNumber);

    /// <summary>
    /// Notify that the observer has been replayed.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The <see cref="EventSequenceNumber"/> it has been replayed to.</param>
    /// <returns>Awaitable task.</returns>
    Task Replayed(EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Notify that a replay started under the given ownership epoch has been replayed.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The <see cref="EventSequenceNumber"/> it has been replayed to.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer replay holds the observer-wide claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task Replayed(EventSequenceNumber lastHandledEventSequenceNumber, ulong? ownershipEpoch);

    /// <summary>
    /// Notify that a replay job finished without proving complete coverage.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The last event handled by the replay.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <param name="jobId">The replay job reporting completion.</param>
    /// <remarks>Ignored when the replay is now run by another job or when a newer replay holds the observer-wide claim under another epoch. <see cref="JobId.NotSet"/> skips the job check.</remarks>
    /// <returns>Awaitable task.</returns>
    Task Replayed(EventSequenceNumber lastHandledEventSequenceNumber, ulong? ownershipEpoch, JobId jobId);

    /// <summary>
    /// Releases a refused full replay without changing progress or resolving failed partitions.
    /// </summary>
    /// <remarks>Leaves retired, removed and non-replaying observers unchanged; quarantined observers remain quarantined.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReleaseRefusedReplay();

    /// <summary>
    /// Releases a refused full replay started under the given ownership epoch without changing progress or resolving failed partitions.
    /// </summary>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer replay holds the observer-wide claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReleaseRefusedReplay(ulong? ownershipEpoch);

    /// <summary>
    /// Releases a refused full replay without changing progress or resolving failed partitions.
    /// </summary>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <param name="jobId">The replay job reporting the refusal.</param>
    /// <remarks>Ignored when the replay is now run by another job or when a newer replay holds the observer-wide claim under another epoch. <see cref="JobId.NotSet"/> skips the job check.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReleaseRefusedReplay(ulong? ownershipEpoch, JobId jobId);

    /// <summary>
    /// Leaves a replay whose job was removed before it was promoted, keeping the observer at the cursor it had before the replay.
    /// </summary>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <param name="jobId">The replay job reporting the cancellation.</param>
    /// <remarks>Does nothing when the report is stale, comes from a replaced job, or arrives while no replay is in progress. Progress and failed partitions are left unchanged.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReplayCancelled(ulong? ownershipEpoch, JobId jobId);

    /// <summary>
    /// Quarantines a replaying observer whose replay job could not prepare its steps, keeping the replay pending.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task ReplayStepsCouldNotBePrepared();

    /// <summary>
    /// Quarantines a replaying observer whose replay job, started under the given ownership epoch, could not prepare its steps, keeping the replay pending.
    /// </summary>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer replay holds the observer-wide claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReplayStepsCouldNotBePrepared(ulong? ownershipEpoch);

    /// <summary>
    /// Quarantines a replaying observer whose replay job could not prepare its steps, keeping the replay pending.
    /// </summary>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <param name="jobId">The replay job reporting the preparation failure.</param>
    /// <remarks>Ignored when the replay is now run by another job or when a newer replay holds the observer-wide claim under another epoch. <see cref="JobId.NotSet"/> skips the job check.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReplayStepsCouldNotBePrepared(ulong? ownershipEpoch, JobId jobId);

    /// <summary>
    /// Releases a refused partition replay and probes catch-up from its persisted live-delivery lower bound.
    /// </summary>
    /// <param name="partition">The partition whose replay was refused.</param>
    /// <param name="heldBackFrom">The first held-back position, or unavailable for a legacy job requiring operator recovery.</param>
    /// <remarks>Does not advance progress or resolve failed partitions. Unknown bounds quarantine the partition; retired, removed and non-replaying partitions are unchanged.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReleaseRefusedPartitionReplay(Key partition, EventSequenceNumber heldBackFrom);

    /// <summary>
    /// Releases a refused partition replay started under the given ownership epoch and probes catch-up from its persisted live-delivery lower bound.
    /// </summary>
    /// <param name="partition">The partition whose replay was refused.</param>
    /// <param name="heldBackFrom">The first held-back position, or unavailable for a legacy job requiring operator recovery.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer replay holds the partition's claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReleaseRefusedPartitionReplay(Key partition, EventSequenceNumber heldBackFrom, ulong? ownershipEpoch);

    /// <summary>
    /// Complete a replay, resolving only failures already present when it began.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The last event handled by the replay.</param>
    /// <param name="replayedPartitions">Partitions and their successfully handled sequence numbers.</param>
    /// <param name="replayedEventTypes">The event types read during the replay.</param>
    /// <param name="replayStartedAt">The time before replay steps were prepared.</param>
    /// <returns>Awaitable task.</returns>
    Task ReplayedSuccessfullySince(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt);

    /// <summary>
    /// Complete a replay started under the given ownership epoch, resolving only failures already present when it began.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The last event handled by the replay.</param>
    /// <param name="replayedPartitions">Partitions and their successfully handled sequence numbers.</param>
    /// <param name="replayedEventTypes">The event types read during the replay.</param>
    /// <param name="replayStartedAt">The time before replay steps were prepared.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer replay holds the observer-wide claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReplayedSuccessfullySince(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt, ulong? ownershipEpoch);

    /// <summary>
    /// Complete a replay job, resolving only failures already present when it began.
    /// </summary>
    /// <param name="lastHandledEventSequenceNumber">The last event handled by the replay.</param>
    /// <param name="replayedPartitions">Partitions and their successfully handled sequence numbers.</param>
    /// <param name="replayedEventTypes">The event types read during the replay.</param>
    /// <param name="replayStartedAt">The time before replay steps were prepared.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <param name="jobId">The replay job reporting completion.</param>
    /// <remarks>Ignored when the replay is now run by another job or when a newer replay holds the observer-wide claim under another epoch. <see cref="JobId.NotSet"/> skips the job check.</remarks>
    /// <returns>Awaitable task.</returns>
    Task ReplayedSuccessfullySince(EventSequenceNumber lastHandledEventSequenceNumber, IReadOnlyDictionary<Key, EventSequenceNumber> replayedPartitions, EventType[] replayedEventTypes, DateTimeOffset replayStartedAt, ulong? ownershipEpoch, JobId jobId);

    /// <summary>
    /// Notify that the partition has been replayed.
    /// </summary>
    /// <param name="partition">The partition that has been replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Notify that a partition replay completed for the specified event types.
    /// </summary>
    /// <param name="partition">The partition that has been replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event handled by that partition.</param>
    /// <param name="replayedEventTypes">The event types included in the replay.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventType[] replayedEventTypes);

    /// <summary>
    /// Notify that a partition replay finished without handling all events.
    /// </summary>
    /// <param name="partition">The partition being replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event sequence number handled before replay stopped.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionReplayPartiallyCompleted(Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Notify that a partition replay finished, including how far the replay read.
    /// </summary>
    /// <param name="partition">The partition being replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event sequence number handled by the replay, or <see cref="EventSequenceNumber.Unavailable"/> when it handled nothing.</param>
    /// <param name="lastScannedEventSequenceNumber">The event sequence number of the last event the replay read for the partition, handled or excluded by the observer's filters. Stopped or selected-type replays that read nothing report HeldBackFrom - 1 when known, or <see cref="EventSequenceNumber.Unavailable"/> when no boundary is available.</param>
    /// <param name="replayedEventTypes">The event types included in the replay, or empty when the replay cannot prove it handled the partition's failed event. Non-empty only proves a complete all-type replay. When no read or held-back boundary is known (legacy jobs or HeldBackFrom at <see cref="EventSequenceNumber.First"/>), catch-up falls back to the partition's start.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, EventType[] replayedEventTypes);

    /// <summary>
    /// Notify that a partition replay started under the given ownership epoch finished, including how far the replay read.
    /// </summary>
    /// <param name="partition">The partition being replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event sequence number handled by the replay, or <see cref="EventSequenceNumber.Unavailable"/> when it handled nothing.</param>
    /// <param name="lastScannedEventSequenceNumber">The event sequence number of the last event the replay read for the partition, as for <see cref="PartitionReplayed(Key, EventSequenceNumber, EventSequenceNumber, EventType[])"/>.</param>
    /// <param name="replayedEventTypes">The event types included in the replay, as for <see cref="PartitionReplayed(Key, EventSequenceNumber, EventSequenceNumber, EventType[])"/>.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer replay holds the partition's claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, EventType[] replayedEventTypes, ulong? ownershipEpoch);

    /// <summary>
    /// Notify that a partition replay job finished, including how far the replay read.
    /// </summary>
    /// <param name="partition">The partition being replayed.</param>
    /// <param name="lastHandledEventSequenceNumber">The last event sequence number handled by the replay, or <see cref="EventSequenceNumber.Unavailable"/> when it handled nothing.</param>
    /// <param name="lastScannedEventSequenceNumber">The last event sequence number read, as for <see cref="PartitionReplayed(Key, EventSequenceNumber, EventSequenceNumber, EventType[])"/>.</param>
    /// <param name="replayedEventTypes">The event types included in the replay, as for <see cref="PartitionReplayed(Key, EventSequenceNumber, EventSequenceNumber, EventType[])"/>.</param>
    /// <param name="ownershipEpoch">The ownership epoch the replay was started under, or null when it carries none.</param>
    /// <param name="jobId">The partition replay job reporting completion.</param>
    /// <remarks>Ignored when the replay is now run by another job or when a newer replay holds the partition's claim under another epoch. <see cref="JobId.NotSet"/> skips the job check.</remarks>
    /// <returns>Awaitable task.</returns>
    Task PartitionReplayed(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, EventType[] replayedEventTypes, ulong? ownershipEpoch, JobId jobId);

    /// <summary>
    /// Notify that the partition has failed.
    /// </summary>
    /// <param name="partition">The partition that failed.</param>
    /// <param name="sequenceNumber">The sequence number of the failure.</param>
    /// <param name="exceptionMessages">All exception messages.</param>
    /// <param name="exceptionStackTrace">The exception stacktrace.</param>
    /// <param name="kind">What kind of thing went wrong. Defaults to <see cref="FailureKind.Unknown"/>.</param>
    /// <param name="episodeId">The recovery episode, or null for live delivery.</param>
    /// <param name="deferralId">The deferral that owned the recovery.</param>
    /// <param name="failurePolicy">The internal webhook recovery decision. Other subscribers use the default retry policy.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionFailed(Key partition, EventSequenceNumber sequenceNumber, IEnumerable<string> exceptionMessages, string exceptionStackTrace, FailureKind kind = FailureKind.Unknown, FailedPartitionId? episodeId = null, Guid? deferralId = null, WebhookDeliveryFailurePolicy failurePolicy = WebhookDeliveryFailurePolicy.Retry);

    /// <summary>
    /// Report a partition failure that carries the internal recovery context, including the replay operation that made the delivery.
    /// </summary>
    /// <param name="partition">The partition that failed.</param>
    /// <param name="sequenceNumber">The sequence number of the failure.</param>
    /// <param name="exceptionMessages">All exception messages.</param>
    /// <param name="exceptionStackTrace">The exception stacktrace.</param>
    /// <param name="kind">What kind of thing went wrong.</param>
    /// <param name="episodeId">The recovery episode, or null for live delivery.</param>
    /// <param name="deferralId">The deferral that owned the recovery.</param>
    /// <param name="context">The internal recovery policy, optional delivery identity and the replay operation.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionFailed(Key partition, EventSequenceNumber sequenceNumber, IEnumerable<string> exceptionMessages, string exceptionStackTrace, FailureKind kind, FailedPartitionId? episodeId, Guid? deferralId, PartitionFailureContext context);

    /// <summary>
    /// Notify that the partition has failed with the original delivery fence.
    /// </summary>
    /// <param name="partition">The partition that failed.</param>
    /// <param name="sequenceNumber">The sequence number of the failure.</param>
    /// <param name="exceptionMessages">All exception messages.</param>
    /// <param name="exceptionStackTrace">The exception stacktrace.</param>
    /// <param name="kind">What kind of thing went wrong.</param>
    /// <param name="context">The internal recovery policy and optional original delivery identity and deadline.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionFailedWithDeliveryFence(Key partition, EventSequenceNumber sequenceNumber, IEnumerable<string> exceptionMessages, string exceptionStackTrace, FailureKind kind, PartitionFailureContext context);

    /// <summary>
    /// Persist a delivery deadline without consuming an attempt.
    /// </summary>
    /// <param name="partition">The partition to defer.</param>
    /// <param name="deferral">The deadline and first unhandled event.</param>
    /// <param name="episodeId">The recovery episode, or null for live delivery.</param>
    /// <param name="expectedDeferralId">The deferral that owned the delivery.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId = null, Guid? expectedDeferralId = null);

    /// <summary>
    /// Persist a delivery deadline made by a replay, recording the replay operation on the failed partition.
    /// </summary>
    /// <param name="partition">The partition to defer.</param>
    /// <param name="deferral">The deadline and first unhandled event.</param>
    /// <param name="episodeId">The recovery episode, or null for live delivery.</param>
    /// <param name="expectedDeferralId">The deferral that owned the delivery.</param>
    /// <param name="replayEpoch">The replay operation that made the delivery.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, ReplayEpoch? replayEpoch);

    /// <summary>
    /// Persist a delivery deadline made by a bounded replay, recording the replay operation and its bound on the failed partition.
    /// </summary>
    /// <param name="partition">The partition to defer.</param>
    /// <param name="deferral">The deadline and first unhandled event.</param>
    /// <param name="episodeId">The recovery episode, or null for live delivery.</param>
    /// <param name="expectedDeferralId">The deferral that owned the delivery.</param>
    /// <param name="replayEpoch">The replay operation that made the delivery.</param>
    /// <param name="replayUpTo">The last event the replay was bounded to, or null when it was not bounded.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, ReplayEpoch? replayEpoch, EventSequenceNumber? replayUpTo);

    /// <summary>
    /// Persist a delivery deadline reported by a retry or replay, with evidence of the start it covered.
    /// </summary>
    /// <param name="partition">The partition to defer.</param>
    /// <param name="deferral">The deadline and first unhandled event.</param>
    /// <param name="episodeId">The recovery episode, or null for live delivery.</param>
    /// <param name="expectedDeferralId">The deferral that owned the delivery.</param>
    /// <param name="context">The retry token or replay job, and any replay epoch and bound.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task PartitionDeferred(Key partition, PartitionDeferral deferral, FailedPartitionId? episodeId, Guid? expectedDeferralId, PartitionFailureContext context);

    /// <summary>
    /// Check recovery ownership and the persisted deadline before delivering.
    /// </summary>
    /// <param name="partition">The partition to deliver.</param>
    /// <param name="episodeId">The recovery episode, or null for a legacy job.</param>
    /// <param name="deferralId">The deferral that owns the delivery.</param>
    /// <returns>Whether delivery may resume now.</returns>
    [AlwaysInterleave]
    Task<bool> CanResumeFailedPartition(Key partition, FailedPartitionId? episodeId = null, Guid? deferralId = null);

    /// <summary>
    /// Records a projection bulk flush's failed partitions with one alert snapshot for the batch.
    /// </summary>
    /// <param name="failedPartitions">The failures returned by the projection sink.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionsFailed(IReadOnlyCollection<Storage.Sinks.FailedPartition> failedPartitions);

    /// <summary>
    /// Notify that the partition has recovered.
    /// </summary>
    /// <param name="partition">The partition that has recovered.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task FailedPartitionRecovered(Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Notify that the partition has recovered, including how far the recovery read.
    /// </summary>
    /// <param name="partition">The partition that has recovered.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event the recovery handled, or <see cref="EventSequenceNumber.Unavailable"/> when it handled nothing.</param>
    /// <param name="lastScannedEventSequenceNumber">The event sequence number of the last event the recovery read for the partition, handled or excluded by the observer's filters, or <see cref="EventSequenceNumber.Unavailable"/> when it read nothing.</param>
    /// <param name="episodeId">The recovery episode, or null for a legacy callback.</param>
    /// <param name="deferralId">The deferral that owned the recovery.</param>
    /// <param name="retryStart">The event sequence number the reporting retry started from, or null when the caller does not know it.</param>
    /// <param name="recoveryToken">The retry start token the reporting retry holds, or null for a retry stored by an earlier version.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task FailedPartitionRecovered(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, FailedPartitionId? episodeId = null, Guid? deferralId = null, EventSequenceNumber? retryStart = null, Guid? recoveryToken = null);

    /// <summary>
    /// Notify that a recovery attempt ended without recovering the partition and without recording a new failure.
    /// </summary>
    /// <param name="partition">The partition that is still failed.</param>
    /// <param name="episodeId">The recovery episode, or null for a legacy callback.</param>
    /// <param name="deferralId">The deferral that owned the recovery.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The retry reminder is removed when the recovery starts, so the partition needs another retry scheduled.
    /// </remarks>
    [AlwaysInterleave]
    Task FailedPartitionNotRecovered(Key partition, FailedPartitionId? episodeId = null, Guid? deferralId = null);

    /// <summary>
    /// Notify that the partition has partially recovered.
    /// </summary>
    /// <param name="partition">The partition that has recovered.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <param name="episodeId">The recovery episode, or null for a legacy callback.</param>
    /// <param name="deferralId">The deferral that owned the recovery.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task FailedPartitionPartiallyRecovered(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, FailedPartitionId? episodeId = null, Guid? deferralId = null);

    /// <summary>
    /// Check if the observer is currently preparing for a catch-up (between the <see cref="CatchUp"/> call and <see cref="RegisterCatchingUpPartitions(IEnumerable{Key})"/> being called).
    /// </summary>
    /// <returns>True if preparing for catch-up, false otherwise.</returns>
    [AlwaysInterleave]
    Task<bool> IsPreparingCatchup();

    /// <summary>
    /// Gets whether catch-up is backing off because consecutive catch-up jobs concluded without moving the observer forward.
    /// </summary>
    /// <returns>True if catch-up should not be started again yet, false otherwise.</returns>
    Task<bool> IsCatchUpBackedOff();

    /// <summary>
    /// Check if the observer currently has any failed partitions.
    /// </summary>
    /// <returns>True if there are failed partitions, false otherwise.</returns>
    [AlwaysInterleave]
    Task<bool> HasFailedPartitions();

    /// <summary>
    /// Check if the observer is currently quarantined.
    /// </summary>
    /// <returns>True if observer is quarantined, false otherwise.</returns>
    [AlwaysInterleave]
    Task<bool> IsObserverQuarantined();

    /// <summary>
    /// Get the keys of all partitions an observer-wide job must leave alone: the failed ones, and those whose stopped catch-up is not settled yet.
    /// </summary>
    /// <returns>Collection of <see cref="Key"/> for the partitions.</returns>
    [AlwaysInterleave]
    Task<IEnumerable<Key>> GetFailedPartitionKeys();

    /// <summary>
    /// Clears observer quarantine and resumes normal state evaluation.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task ClearObserverQuarantine();

    /// <summary>
    /// Retire and remove this namespace's observer after its operational incidents have been cleared.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Rechecks subscription and activity inside the non-interleaved call. Removal is forward-only and
    /// nontransactional: failure may leave committed retirement or partially deleted resources. Retry continues
    /// cleanup without restoring Active. The source record is deleted last; absent sources are never created.
    /// </remarks>
    Task Remove();

    /// <summary>
    /// Retire the observer: stop it consuming events and end its failures, keeping its records in place.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Used when a projection is retired. Failed partitions and their reminders are discarded and alert incidents
    /// end as Removed. Normal unsubscription disconnects an observing observer, while a quarantined observer
    /// stays quarantined without routing or changing replay progress or handled counts.
    /// The durable Retired disposition suppresses retained quarantine across crashes. A failed reconciliation
    /// fails this call and is retried by the lifetime alert reminder; the manager retains the orphan for retry.
    /// Failure does not undo committed retirement. Automatic subscription recovery leaves it retired.
    /// Explicit registration discards retained episodes before establishing a fresh active lifecycle.
    /// </remarks>
    Task Retire();

    /// <summary>
    /// Catch up the observer.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task CatchUp();

    /// <summary>
    /// Register partitions that the observer is catching up.
    /// </summary>
    /// <param name="partitions">Collection of <see cref="Key">partitions</see>.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task RegisterCatchingUpPartitions(IEnumerable<Key> partitions);

    /// <summary>
    /// Register a catch-up job's delivery scope if the job still owns the observer-wide claim.
    /// </summary>
    /// <param name="jobId">The catch-up job.</param>
    /// <param name="ownershipEpoch">The job's claim epoch, or null for a legacy job.</param>
    /// <param name="partitions">Partitions the job delivers to.</param>
    /// <param name="walkingEveryPartition">Whether a single step walks the entire observer.</param>
    /// <param name="preparingSteps">Whether this is the first preparation of the job.</param>
    /// <returns>True when the job may deliver to the registered scope.</returns>
    [AlwaysInterleave]
    Task<bool> RegisterCatchingUpPartitions(JobId jobId, ulong? ownershipEpoch, IEnumerable<Key> partitions, bool walkingEveryPartition = false, bool preparingSteps = false);

    /// <summary>
    /// Notify that the observer has been caught up.
    /// </summary>
    /// <param name="jobId">The <see cref="JobId"/> of the catch-up job that has concluded.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task CaughtUp(JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Notify that the observer has been caught up, including how far the catchup read.
    /// </summary>
    /// <remarks>
    /// Retained only for wire compatibility within the current major; scheduled for removal in the next major.
    /// Has no production caller and skips concluded-job bookkeeping. Callers must use the job-owned
    /// <see cref="CaughtUp(JobId, EventSequenceNumber, EventSequenceNumber)"/> overload instead.
    /// </remarks>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <param name="lastScannedEventSequenceNumber">The event sequence number of the last event the catchup read, handled or excluded by the observer's filters, or <see cref="EventSequenceNumber.Unavailable"/> when the catchup did not complete every step.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task CaughtUp(EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber);

    /// <summary>
    /// Notify that a specific catch-up job concluded, including how far it read.
    /// </summary>
    /// <param name="jobId">The catch-up job that concluded.</param>
    /// <param name="lastHandledEventSequenceNumber">The last handled event.</param>
    /// <param name="lastScannedEventSequenceNumber">The last scanned event, or unavailable when not every step completed.</param>
    /// <returns>Awaitable task.</returns>
    [AlwaysInterleave]
    Task CaughtUp(JobId jobId, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber);

    /// <summary>
    /// Notify that the partition was caught.
    /// </summary>
    /// <param name="partition">The partition that has caught up.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionCaughtUp(Key partition, EventSequenceNumber lastHandledEventSequenceNumber);

    /// <summary>
    /// Notify that the partition was caught up, including how far the catchup read.
    /// </summary>
    /// <param name="partition">The partition that has caught up.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <param name="lastScannedEventSequenceNumber">The event sequence number of the last event the catchup read for the partition, handled or excluded by the observer's filters, or <see cref="EventSequenceNumber.Unavailable"/> when the catchup did not complete.</param>
    /// <returns>Awaitable task.</returns>
    Task PartitionCaughtUp(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber);

    /// <summary>
    /// Notify that a partition catch-up started under the given ownership epoch was caught up, including how far it read.
    /// </summary>
    /// <param name="partition">The partition that has caught up.</param>
    /// <param name="lastHandledEventSequenceNumber">The event sequence number of the last event that was handled in the catchup.</param>
    /// <param name="lastScannedEventSequenceNumber">The event sequence number of the last event the catchup read for the partition, or <see cref="EventSequenceNumber.Unavailable"/> when the catchup did not complete.</param>
    /// <param name="ownershipEpoch">The ownership epoch the catch-up was started under, or null when it carries none.</param>
    /// <remarks>Ignored when a newer catch-up holds the partition's claim under another epoch.</remarks>
    /// <returns>Awaitable task.</returns>
    Task PartitionCaughtUp(Key partition, EventSequenceNumber lastHandledEventSequenceNumber, EventSequenceNumber lastScannedEventSequenceNumber, ulong? ownershipEpoch);

    /// <summary>
    /// Attempt to recover a failed partition.
    /// </summary>
    /// <param name="partition">The partition that is failed.</param>
    /// <returns>The <see cref="PartitionRecoveryOutcome"/> describing what happened.</returns>
    Task<PartitionRecoveryOutcome> TryStartRecoverJobForFailedPartition(Key partition);

    /// <summary>
    /// Clear the quarantine of a single failed partition and reset its retry budget, keeping its attempt history.
    /// </summary>
    /// <param name="partition">The quarantined partition.</param>
    /// <param name="retry">Whether to start recovering the partition immediately.</param>
    /// <returns>The <see cref="ClearPartitionQuarantineResult"/> describing what happened.</returns>
    Task<ClearPartitionQuarantineResult> ClearPartitionQuarantine(Key partition, bool retry);

    /// <summary>
    /// Clear all failed partition records for the observer, giving an operator a supported way to recover a wedged
    /// observer without direct storage surgery.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task ClearFailedPartitions();

    /// <summary>
    /// Fast forward the observer to the tail of the event sequence, skipping all events it has not yet handled
    /// without invoking its subscriber.
    /// </summary>
    /// <returns>The <see cref="FastForwardResult"/> describing what happened.</returns>
    Task<FastForwardResult> FastForward();

    /// <summary>
    /// Position a brand new observer at the tail of the event sequence, so that it does not observe history that
    /// predates its first registration.
    /// </summary>
    /// <remarks>
    /// Only an observer that has never been persisted is positioned. One that already has state keeps its position,
    /// which makes the call safe to repeat on every registration. Call it before subscribing.
    /// </remarks>
    /// <returns>True if the observer was new and has been positioned at the tail, false if it already existed.</returns>
    Task<bool> StartAtTailWhenNew();

    /// <summary>
    /// Attempt to recover all failed partitions.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task TryRecoverAllFailedPartitions();

    /// <summary>
    /// Handle events for an <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="partition"><see cref="Key"/> to handle events for.</param>
    /// <param name="events">Collection of <see cref="AppendedEvent"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task Handle(Key partition, IEnumerable<AppendedEvent> events);

    /// <summary>
    /// Handle a page of events spanning several partitions. Each partition settles on its own: a partition that fails
    /// is parked while the others in the page carry on. Handling a page of one partition is the same as <see cref="Handle(Key, IEnumerable{AppendedEvent})"/>.
    /// </summary>
    /// <param name="batches">The <see cref="ObserverPartitionBatch"/> of each partition in the page, each in sequence order.</param>
    /// <returns>Awaitable task.</returns>
    Task HandlePage(IReadOnlyList<ObserverPartitionBatch> batches);

    /// <summary>
    /// Runs one watchdog pass and, when the activation was only woken to run it, releases the observer again.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The safety net of a dormant observer (decision 0034): the appended events queue calls this on a jittered interval, which
    /// activates the observer from its durable subscription, lets it check that its client is still there and that nothing
    /// is owed, and releases it again when it is dormant. An activation that has handled events since it was woken keeps its
    /// ordinary dormancy period instead.
    /// </remarks>
    Task RunWatchdogOnce();
}
