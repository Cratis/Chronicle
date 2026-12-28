// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Delivers the events of one <see cref="AppendedEventsQueue"/> to one observer, at that observer's own pace.
/// </summary>
/// <remarks>
/// Every observer subscribed to a queue gets its own lane, so a slow observer only delays itself: the queue routes
/// each batch to the lanes of the observers it matches and moves on without waiting for any of them. A lane keeps
/// the order the queue routed the events in and delivers them one call at a time, which is what an observer's single
/// next-event-sequence-number needs. A lane that has fallen behind coalesces its backlog into one delivery.
/// </remarks>
internal sealed class AppendedEventsQueueObserverLane
{
    /// <summary>
    /// Upper bound on how many routed batches one delivery coalesces.
    /// </summary>
    internal const int MaxCoalescedBatchesPerDelivery = 100;

    readonly Channel<Routed> _channel = Channel.CreateUnbounded<Routed>(new UnboundedChannelOptions
    {
        SingleReader = true,
        SingleWriter = true
    });

    readonly Func<AppendedEventsQueueObserverLane, IReadOnlyList<AppendedEvent>, Task> _deliver;
    readonly Action<int> _settled;
    readonly Action<Exception> _failed;
    readonly Action<AppendedEventsQueueObserverLane, IReadOnlyList<AppendedEvent>>? _discarded;
    readonly Task _after;
    int _pendingBatches;
    int _pendingEvents;
    volatile bool _isClosed;
    volatile bool _reportsDiscarded;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppendedEventsQueueObserverLane"/> class.
    /// </summary>
    /// <param name="subscription">The <see cref="AppendedEventsQueueObserverSubscription"/> the lane delivers for.</param>
    /// <param name="observer">The <see cref="IObserver"/> grain the lane delivers to.</param>
    /// <param name="deliver">Delivers events, in sequence order, to the observer; it should stop once the lane is closed.</param>
    /// <param name="settled">Called with the number of queued batches a delivery (or a discard) has settled.</param>
    /// <param name="failed">Called when a delivery throws; the lane carries on with the next delivery.</param>
    /// <param name="run">Starts the lane's worker.</param>
    /// <param name="after">Optional work the lane waits for before its first delivery - the retired lane of the same observer, so two lanes never deliver to one observer at the same time.</param>
    /// <param name="discarded">Called with the events of a routed delivery that the lane dropped because it was closed before delivering them.</param>
    public AppendedEventsQueueObserverLane(
        AppendedEventsQueueObserverSubscription subscription,
        IObserver observer,
        Func<AppendedEventsQueueObserverLane, IReadOnlyList<AppendedEvent>, Task> deliver,
        Action<int> settled,
        Action<Exception> failed,
        Func<Func<Task>, Task> run,
        Task? after = null,
        Action<AppendedEventsQueueObserverLane, IReadOnlyList<AppendedEvent>>? discarded = null)
    {
        _after = after ?? Task.CompletedTask;
        ObserverKey = subscription.ObserverKey;
        Subscription = subscription;
        Observer = observer;
        _deliver = deliver;
        _settled = settled;
        _failed = failed;
        _discarded = discarded;
        Completion = run(Run) ?? Task.CompletedTask;
    }

    /// <summary>
    /// Gets the <see cref="ObserverKey"/> of the observer the lane delivers to.
    /// </summary>
    public ObserverKey ObserverKey { get; }

    /// <summary>
    /// Gets the <see cref="IObserver"/> grain the lane delivers to, resolved once when the lane is created.
    /// </summary>
    public IObserver Observer { get; }

    /// <summary>
    /// Gets or sets the subscription the lane currently delivers for. A re-subscription of the same observer replaces it
    /// and keeps the lane. Only read and written under the queue's subscriptions lock.
    /// </summary>
    public AppendedEventsQueueObserverSubscription Subscription { get; set; }

    /// <summary>
    /// Gets the task that completes once the lane has stopped and settled everything routed to it.
    /// </summary>
    public Task Completion { get; }

    /// <summary>
    /// Gets the number of queued batches routed to the lane and not yet settled.
    /// </summary>
    public int PendingBatches => Volatile.Read(ref _pendingBatches);

    /// <summary>
    /// Gets the number of events routed to the lane and not yet delivered.
    /// </summary>
    public int PendingEvents => Volatile.Read(ref _pendingEvents);

    /// <summary>
    /// Gets a value indicating whether the lane has been closed and discards what it still holds.
    /// </summary>
    public bool IsClosed => _isClosed;

    /// <summary>
    /// Gets a value indicating whether the close requested a notice for events that will not be delivered live.
    /// </summary>
    public bool ReportsDiscarded => _reportsDiscarded;

    /// <summary>
    /// Routes events to the lane.
    /// </summary>
    /// <param name="events">The events, in sequence order, that the observer subscribes to.</param>
    /// <param name="batches">The number of queued batches the events came from.</param>
    /// <returns>True if the lane accepted the events; false if it has been closed or completed.</returns>
    public bool TryRoute(IReadOnlyList<AppendedEvent> events, int batches)
    {
        if (_isClosed)
        {
            return false;
        }

        Interlocked.Add(ref _pendingBatches, batches);
        Interlocked.Add(ref _pendingEvents, events.Count);
        if (_channel.Writer.TryWrite(new(events, batches)))
        {
            return true;
        }

        Interlocked.Add(ref _pendingBatches, -batches);
        Interlocked.Add(ref _pendingEvents, -events.Count);
        return false;
    }

    /// <summary>
    /// Stops the lane after it has delivered everything already routed to it.
    /// </summary>
    public void Complete() => _channel.Writer.TryComplete();

    /// <summary>
    /// Stops the lane and discards events that have not been dispatched. An observer call already in flight
    /// runs to completion.
    /// </summary>
    /// <param name="reportDiscarded">Whether routed deliveries dropped because of the close are reported through the discarded callback; set when the observer is spilled to catch-up and has to learn what it will not receive live.</param>
    public void Close(bool reportDiscarded = false)
    {
        _reportsDiscarded |= reportDiscarded;
        _isClosed = true;
        _channel.Writer.TryComplete();
    }

    /// <summary>
    /// Reports events dropped by a close that requested discard notices.
    /// </summary>
    /// <param name="events">The undispatched events, in sequence order.</param>
    public void ReportDiscarded(IReadOnlyList<AppendedEvent> events)
    {
        if (events.Count == 0)
        {
            return;
        }

        if (IsClosed && ReportsDiscarded)
        {
            _discarded?.Invoke(this, events);
        }
    }

    static bool IsInSequenceOrder(List<AppendedEvent> events)
    {
        for (var index = 1; index < events.Count; index++)
        {
            if (events[index].Context.SequenceNumber < events[index - 1].Context.SequenceNumber)
            {
                return false;
            }
        }

        return true;
    }

    async Task Run()
    {
        // The retired lane of the same observer may still be inside a delivery; nothing is delivered until it has settled.
#pragma warning disable RCS1075 // The retired lane reports its own failures; this lane only needs it to have settled
        try
        {
            await _after;
        }
        catch (Exception)
        {
            // Settled, however it ended.
        }
#pragma warning restore RCS1075

        var reader = _channel.Reader;
        while (await reader.WaitToReadAsync())
        {
            IReadOnlyList<AppendedEvent>? single = null;
            List<AppendedEvent>? merged = null;
            var batches = 0;
            var eventCount = 0;
            var drained = 0;
            while (drained < MaxCoalescedBatchesPerDelivery && reader.TryRead(out var routed))
            {
                if (drained == 0)
                {
                    // The common case is one routed batch: hand it on as it is, without copying it.
                    single = routed.Events;
                }
                else
                {
                    merged ??= [.. single!];
                    merged.AddRange(routed.Events);
                }

                batches += routed.Batches;
                eventCount += routed.Events.Count;
                drained++;
            }

            if (drained == 0)
            {
                continue;
            }

            try
            {
                var events = single!;
                if (merged is not null)
                {
                    // Each routed batch is in sequence order already; merging several only needs a stable re-sort
                    // when they were routed out of order.
                    events = IsInSequenceOrder(merged)
                        ? merged
                        : [.. merged.OrderBy(@event => @event.Context.SequenceNumber)];
                }

                if (_isClosed)
                {
                    ReportDiscarded(events);
                }
                else
                {
                    await _deliver(this, events);
                }
            }
            catch (Exception ex)
            {
                // The observer's own partition-failure and catch-up machinery recovers what was not delivered; the
                // lane must keep going, or every later event for this observer would pile up behind a dead worker.
                _failed(ex);
            }
            finally
            {
                Interlocked.Add(ref _pendingBatches, -batches);
                Interlocked.Add(ref _pendingEvents, -eventCount);
                _settled(batches);
            }
        }
    }

    sealed record Routed(IReadOnlyList<AppendedEvent> Events, int Batches);
}
