// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Waits, for an observer of a live rehearsal, until production's observer has handled what the rehearsal saw.
/// </summary>
/// <remarks>
/// <para>
/// An event of a rehearsal records the tail of production it saw: its watermark. When it is the first event of the
/// rehearsal to change an instance, the instance is copied from production's read model, and the copies of production's
/// events up to the watermark are not applied to it again: they come before the event in the rehearsal's event log. So
/// production's observer must have handled every event it observes up to the watermark before the copy is taken, or
/// the copy would miss them for good. This is the lag rule.
/// </para>
/// <para>
/// When production's observer is ahead, the copy holds production's events after the watermark too. The overlay records
/// that as the copy's splice point, and their copies are not applied again either. That is the lead rule; see
/// <see cref="Storage.Sinks.Overlays.OverlaySink"/>.
/// </para>
/// </remarks>
public static class ProductionCatchUp
{
    /// <summary>
    /// How long an observer of a rehearsal waits for production's observer before it delivers the events again later.
    /// </summary>
    public static readonly TimeSpan MaximumWait = TimeSpan.FromSeconds(5);

    static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(25);

    /// <summary>
    /// Get the watermark production's observer must have handled before events of a rehearsal are handled.
    /// </summary>
    /// <param name="key">The <see cref="ObserverKey"/> of the rehearsal's observer.</param>
    /// <param name="events">The events about to be handled.</param>
    /// <returns>The highest watermark of the rehearsal's own events, or null when there is nothing to wait for.</returns>
    public static EventSequenceNumber? WatermarkToWaitFor(ObserverKey key, IEnumerable<AppendedEvent> events)
    {
        if (!key.EventSequenceId.IsEventLog || BranchScope.FromNamespace(key.Namespace) is not { IsRehearsal: true })
        {
            return null;
        }

        EventSequenceNumber? highest = null;
        foreach (var @event in events.Where(_ => !BranchProvenance.IsMirrored(_.Context.Causation)))
        {
            if (BranchProvenance.WatermarkOf(@event.Context.Causation) is { IsActualValue: true } watermark && (highest is null || watermark.Value > highest.Value))
            {
                highest = watermark;
            }
        }

        return highest;
    }

    /// <summary>
    /// Check whether production's observer has handled every event it observes up to a watermark.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="storage">The <see cref="IStorage"/>.</param>
    /// <param name="key">The <see cref="ObserverKey"/> of the rehearsal's observer.</param>
    /// <param name="partition">The partition about to be handled.</param>
    /// <param name="watermark">The watermark.</param>
    /// <returns>True when production's observer has handled everything up to the watermark and owes no catch-up or recovery for the partition.</returns>
    public static async Task<bool> HasCaughtUp(IGrainFactory grainFactory, IStorage storage, ObserverKey key, Key partition, EventSequenceNumber watermark)
    {
        var scope = BranchScope.FromNamespace(key.Namespace)!;
        var production = grainFactory.GetGrain<IObserver>(new ObserverKey(key.ObserverId, key.EventStore, scope.OriginNamespace, EventSequenceId.Log));
        if ((await production.GetFailedPartitionKeys()).Contains(partition))
        {
            return false;
        }

        var state = await production.GetState();
        var next = state.NextEventSequenceNumber;
        if (!state.IsReplaying && next.IsActualValue && next.Value > watermark.Value)
        {
            return true;
        }

        var eventTypes = await production.GetEventTypes();
        var nextObserved = await storage
            .GetEventStore(key.EventStore)
            .GetNamespace(scope.OriginNamespace)
            .GetEventSequence(EventSequenceId.Log)
            .GetNextSequenceNumberGreaterOrEqualThan(next.IsActualValue ? next : EventSequenceNumber.First, eventTypes);
        return !state.IsReplaying && (!nextObserved.IsActualValue || nextObserved.Value > watermark.Value);
    }

    /// <summary>
    /// Wait, within <see cref="MaximumWait"/>, until production's observer has handled every event it observes up to a watermark.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/>.</param>
    /// <param name="storage">The <see cref="IStorage"/>.</param>
    /// <param name="key">The <see cref="ObserverKey"/> of the rehearsal's observer.</param>
    /// <param name="partition">The partition about to be handled.</param>
    /// <param name="watermark">The watermark.</param>
    /// <param name="clock">The <see cref="TimeProvider"/>.</param>
    /// <returns>True when it caught up in time.</returns>
    public static async Task<bool> WaitFor(IGrainFactory grainFactory, IStorage storage, ObserverKey key, Key partition, EventSequenceNumber watermark, TimeProvider clock)
    {
        var deadline = clock.GetUtcNow() + MaximumWait;
        while (true)
        {
            if (await HasCaughtUp(grainFactory, storage, key, partition, watermark))
            {
                return true;
            }

            if (clock.GetUtcNow() >= deadline)
            {
                return false;
            }

            await Task.Delay(_pollInterval, clock);
        }
    }

    /// <summary>
    /// Create the result telling the rehearsal's observer to deliver the events again, as production has not caught up.
    /// </summary>
    /// <param name="events">The events that were not handled.</param>
    /// <param name="origin">The <see cref="ObservationOrigin"/> of the delivery.</param>
    /// <param name="clock">The <see cref="TimeProvider"/>.</param>
    /// <returns>A deferred <see cref="ObserverSubscriberResult"/> for a live delivery or a retry; a failed one for catch-up, which retries it as a failed partition.</returns>
    public static ObserverSubscriberResult NotCaughtUp(IEnumerable<AppendedEvent> events, ObservationOrigin origin, TimeProvider clock) =>
        origin is ObservationOrigin.Live or ObservationOrigin.Retry
            ? ObserverSubscriberResultDeferrals.Deferred(EventSequenceNumber.Unavailable, MaximumWait, clock.GetUtcNow()).ResumingDeferralWithin(events)
            : ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Waiting for production's observer to handle the events the rehearsal saw");
}
