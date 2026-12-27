// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Diagnostics;
using System.Threading.Channels;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage;
using Cratis.Metrics;
using Cratis.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Placement;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents the state of <see cref="AppendedEventsQueues"/>.
/// </summary>
/// <remarks>
/// The queue is collected like any other grain when it owes nothing: it keeps itself only while it holds live subscriptions,
/// queued or in-flight deliveries, catch-up triggers or rings. What it holds is rebuilt lazily: the observers it serves come
/// from the routing table and their stored cursors, and an observer whose live subscription was lost is rung by its next event.
/// </remarks>
[PreferLocalPlacement]
public partial class AppendedEventsQueue : Grain, IAppendedEventsQueue, IDisposable
{
    /// <summary>
    /// The most sequential per-partition deliveries one coalesced dispatch may cost a live observer before it is moved to its catch-up path.
    /// </summary>
    /// <remarks>
    /// Live delivery makes one sequential <c language="csharp">Handle</c> call per run of consecutive same-partition events, each of which persists
    /// observer state. Past this many runs, catch-up (parallel per partition, page-based) is cheaper and gives the same no-loss
    /// guarantee. Do not lower it without benchmark evidence.
    /// </remarks>
    internal const int MaxPartitionRunsPerLiveDispatch = 256;

    /// <summary>
    /// Upper bound on how many queued batches a single dispatch coalesces before delivering. Bounds the size of the
    /// merged batch (and therefore the work of one dispatch); any remaining backlog is drained on the next loop pass.
    /// </summary>
    const int MaxCoalescedBatchesPerDispatch = 100;

    static readonly TimeSpan _catchupTriggerRetryBaseDelay = TimeSpan.FromMilliseconds(200);
    static readonly TimeSpan _catchupTriggerRetryMaxDelay = TimeSpan.FromSeconds(5);
    static readonly TimeSpan[] _discardNoticeRetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];
    static readonly TimeSpan _catchupTriggerWarningBudget = TimeSpan.FromMinutes(2);

    readonly ITaskFactory _taskFactory;
    readonly IGrainFactory _grainFactory;
    readonly IMeter<AppendedEventsQueue> _meter;
    readonly MetricNames _metricNames;
    readonly ILogger<AppendedEventsQueue> _logger;
    readonly IShutdownDrainBudget? _stopBudget;
    readonly IStorage? _storage;
    readonly ILiveDeliveryAdmission? _liveDeliveryAdmission;
    readonly int _queueCount;
    readonly Observers _observers;
    readonly Channel<IReadOnlyList<AppendedEvent>> _channel;
    readonly int _queueDepletionWaitTimeoutMs;
    readonly AsyncManualResetEvent _queueEmptyEvent = new();
    readonly Lock _subscriptionsLock = new();
    readonly System.Collections.Concurrent.ConcurrentDictionary<ObserverKey, bool> _pageObservers = new();
    readonly List<AppendedEventsQueueObserverSubscription> _subscriptions = [];
    readonly List<Task> _catchupTriggers = [];
    readonly Dictionary<ObserverKey, AppendedEventsQueueObserverLane> _lanes = [];
    readonly Dictionary<ObserverKey, CatchupTrigger> _catchupTriggersByObserver = [];
    readonly CancellationTokenSource _catchupCancellation = new();
    readonly CancellationToken _catchupCancellationToken;
    readonly int _laneCapacity;
    readonly int _laneEventCapacity;
    readonly Dictionary<ObserverKey, Task> _retiredLanes = [];
    readonly SuspectedSkipWarningLimiter _suspectedUndeliveredLimiter = new();
    int _pendingItems;
    int _channelEvents;
    Task _queueTask = Task.CompletedTask;
    bool _isDisposed;
    bool _isDraining;
    volatile bool _isResetting;
    AppendedEventsQueueMetrics? _metrics;
    EventSequenceKey _eventSequenceKey = EventSequenceKey.NotSet;
    int _queueId;

    /// <summary>
    /// Initializes a new instance of the <see cref="AppendedEventsQueue"/> class.
    /// </summary>
    /// <param name="taskFactory"><see cref="ITaskFactory"/> for creating tasks.</param>
    /// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
    /// <param name="meter"><see cref="IMeterScope{T}"/> for metering.</param>
    /// <param name="options"><see cref="IOptions{T}"/> for <see cref="ChronicleOptions"/>.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    /// <param name="stopBudget">The shared deadline; optional for standalone specification queues.</param>
    /// <param name="storage">The <see cref="IStorage"/> the queue compares its subscriptions with; optional for standalone specification queues.</param>
    /// <param name="wakeAdmission">The <see cref="IWakeAdmission"/> that bounds how many dormant observers wake at once; without it wakes are not bounded.</param>
    /// <param name="dormantObserverGauge">The <see cref="IDormantObserverGauge"/> the queue reports its dormant observers to; optional for standalone specification queues.</param>
    /// <param name="routing">The silo-local routing table the queue compares its own matching with; without it nothing is compared.</param>
    /// <param name="liveDeliveryAdmission">The <see cref="ILiveDeliveryAdmission"/> that bounds concurrent live deliveries; without it live deliveries are unbounded.</param>
    public AppendedEventsQueue(
        ITaskFactory taskFactory,
        IGrainFactory grainFactory,
        [FromKeyedServices(WellKnown.MeterName)] IMeter<AppendedEventsQueue> meter,
        IOptions<ChronicleOptions> options,
        ILogger<AppendedEventsQueue> logger,
        IShutdownDrainBudget? stopBudget = null,
        IStorage? storage = null,
        IWakeAdmission? wakeAdmission = null,
        IDormantObserverGauge? dormantObserverGauge = null,
        Observation.ObserverRouting.IObservers? routing = null,
        ILiveDeliveryAdmission? liveDeliveryAdmission = null)
    {
        _routing = routing;
        _dormantObserverGauge = dormantObserverGauge;
        _wakeAdmission = wakeAdmission;
        _liveDeliveryAdmission = liveDeliveryAdmission;
        _taskFactory = taskFactory;
        _grainFactory = grainFactory;
        _meter = meter;
        _metricNames = options.Value.Telemetry.MetricNames;
        _logger = logger;
        _stopBudget = stopBudget;
        _storage = storage;
        _queueCount = options.Value.Events.Queues;
        _observers = options.Value.Observers;
        _catchupCancellationToken = _catchupCancellation.Token;

        var eventsConfig = options.Value.Events;
        _queueDepletionWaitTimeoutMs = eventsConfig.QueueDepletionWaitTimeoutMilliseconds;
        var capacity = eventsConfig.QueueBoundedCapacity;
        _laneCapacity = capacity;
        _laneEventCapacity = eventsConfig.QueueBoundedEvents;
        _channel = capacity > 0
            ? Channel.CreateBounded<IReadOnlyList<AppendedEvent>>(new BoundedChannelOptions(capacity)
            {
                // Wait mode is load-bearing for the spill: with the channel full, TryWrite returns false (rather than
                // dropping), which is how Enqueue detects overflow and spills to catch-up instead of blocking.
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            })
            : Channel.CreateUnbounded<IReadOnlyList<AppendedEvent>>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

        StartQueueHandler();
    }

    /// <summary>
    /// Gets or sets the metrics the queue records to; set on activation, and by specifications that listen to them.
    /// </summary>
    internal AppendedEventsQueueMetrics? Metrics
    {
        get => _metrics;
        set => _metrics = value;
    }

    /// <summary>
    /// Gets or sets the clock used for catch-up trigger deadlines and retry delays.
    /// </summary>
    internal TimeProvider CatchupTimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Gets whether no new delivery work is admitted: the queue is disposed or draining.
    /// </summary>
    bool RefusesNewWork => _isDisposed || _isDraining;

    /// <summary>
    /// Gets whether the kernel stop has begun, after which this silo queues no more live delivery.
    /// </summary>
    bool IsStopping => _stopBudget?.IsStopping == true;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        var queueId = (int)this.GetPrimaryKeyLong(out var key);
        Identify(EventSequenceKey.Parse(key!), queueId);
        _metrics = _meter.BeginScope(key!, queueId, _metricNames);
        _dormantGaugeRegistration = _dormantObserverGauge?.Register(_eventSequenceKey, () => DormantCount);
        ConfigureDormantSafetyNet();
        await ReadInstances();
        await base.OnActivateAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        _isDraining = true;
        _channel.Writer.TryComplete();

        // An ordinary grain deactivation must not start or consume the kernel's future shutdown budget.
        using var standaloneDeadline = _stopBudget?.IsStopping != true
            ? new CancellationTokenSource(_stopBudget?.Timeout ?? TimeSpan.FromSeconds(8))
            : null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, standaloneDeadline?.Token ?? _stopBudget!.Token);
        try
        {
            await _queueTask.WaitAsync(deadline.Token);
            await Task.WhenAll(StopLanes(discard: false)).WaitAsync(deadline.Token);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            _logger.DrainUnfinished(_eventSequenceKey, _pendingItems);
        }
        finally
        {
            Dispose();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Enqueue never blocks on observer consumption. When the bounded channel is full the batch is not queued;
    /// instead the queue's subscribed observers are spilled to their catch-up path (see <see cref="SpillToCatchup"/>),
    /// which re-reads the exact missed range from each observer's persisted next-event-sequence-number by cursor.
    /// This deliberately relaxes the previous back-pressure guarantee — an append no longer waits for observers to
    /// drain — so a slow observer can never stall appends. No event is lost: the events are already durable in the
    /// event log before they are enqueued, and the observer's cursor is not advanced past the skipped range.
    /// </remarks>
    public Task Enqueue(IEnumerable<AppendedEvent> appendedEvents)
    {
        var batch = appendedEvents as AppendedEvent[] ?? appendedEvents.ToArray();
        if (TrySpillWhileStopping(batch)) return Task.CompletedTask;

        if (RefusesNewWork)
        {
            // Events are durable; a new owner catches up from the observers' persisted cursors.
            return Task.CompletedTask;
        }

        Interlocked.Increment(ref _pendingItems);
        _queueEmptyEvent.Reset();
        KeepWhileOwed();

        // The channel is bounded in batches, and a batch can hold any number of events, so it is bounded in events too.
        // A batch that arrives while nothing else waits is always taken: it can only be spilled by the lanes.
        var queuedEvents = Interlocked.Add(ref _channelEvents, batch.Length);
        var withinEventCapacity = _laneEventCapacity <= 0 || queuedEvents == batch.Length || queuedEvents <= _laneEventCapacity;
        if (withinEventCapacity && _channel.Writer.TryWrite(batch))
        {
            _metrics?.EventsEnqueued(batch.Length);
            return Task.CompletedTask;
        }

        Interlocked.Add(ref _channelEvents, -batch.Length);
        if (Interlocked.Decrement(ref _pendingItems) == 0)
        {
            _queueEmptyEvent.Set();
        }

        // Only the observers this batch was meant for lose their place; the others never needed it, so they stay live.
        SpillSubscribersMatchingToCatchup(batch);
        _metrics?.EventsSpilledToCatchup(batch.Length);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task ResetForDevelopment()
    {
        _isResetting = true;
        _isDraining = true;
        await _catchupCancellation.CancelAsync();
        Task[] catchupTriggers;
        lock (_subscriptionsLock)
        {
            _subscriptions.Clear();
            _releasedWhileDormant.Clear();
            catchupTriggers = [.. _catchupTriggers];
        }

        _channel.Writer.TryComplete();

        // The worker owns the channel reader. It discards the backlog, but must settle any delivery already in flight
        // before storage can be wiped. A reset failure propagates; a deadline must not turn an unfinished reset green.
        await _queueTask;
        await Task.WhenAll(StopLanes(discard: true));
        await Task.WhenAll(catchupTriggers);
    }

    /// <inheritdoc/>
    public Task SpillToCatchup()
    {
        SpillSubscribersToCatchup();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task SpillMatchingToCatchup(IEnumerable<AppendedEvent> appendedEvents)
    {
        if (RefusesNewWork) return Task.CompletedTask;
        var batch = appendedEvents as AppendedEvent[] ?? appendedEvents.ToArray();
        if (batch.Length > 0) SpillSubscribersMatchingToCatchup(batch, AppendedEventsQueueSpillReasons.CommittedOutsideLiveDelivery);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Subscribe(ObserverKey observerKey, EventTypeSet eventTypes, ObserverFilters? filters = null)
    {
        lock (_subscriptionsLock)
        {
            if (_isResetting)
            {
                return Task.CompletedTask;
            }

            // Replace any existing subscription for this observer instead of appending a
            // duplicate. Re-subscription is legitimate (the Observing state may be entered
            // multiple times during the observer's lifetime as it cycles through Routing for
            // catch-up); each entry would otherwise leave stale duplicates behind and cause
            // observer.Handle to be invoked multiple times for the same event.
            _subscriptions.RemoveAll(subscription => subscription.ObserverKey == observerKey);
            NoteSubscribed(observerKey);
            RegisterLiveSubscription(new(observerKey, eventTypes, filters));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task SubscribeToAllEventTypes(ObserverKey observerKey, ObserverFilters? filters = null)
    {
        lock (_subscriptionsLock)
        {
            if (_isResetting)
            {
                return Task.CompletedTask;
            }

            _subscriptions.RemoveAll(subscription => subscription.ObserverKey == observerKey);
            NoteSubscribed(observerKey);
            RegisterLiveSubscription(new(observerKey, [], filters, AllEventTypes: true));
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Unsubscribe(ObserverKey observerKey)
    {
        if (_isDisposed)
        {
            return Task.CompletedTask;
        }

        lock (_subscriptionsLock)
        {
            _subscriptions.RemoveAll(subscription => subscription.ObserverKey == observerKey);
            CloseLane(observerKey);
            _pageObservers.TryRemove(observerKey, out _);
            _releasedWhileDormant.Remove(observerKey.ObserverId);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<AppendedEventsQueueObserverSubscription>> GetSubscriptions()
    {
        lock (_subscriptionsLock)
        {
            return Task.FromResult<IReadOnlyList<AppendedEventsQueueObserverSubscription>>([.. _subscriptions]);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_subscriptionsLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _catchupCancellation.Cancel();
            _catchupCancellation.Dispose();
        }
        _channel.Writer.TryComplete();
        StopLanes(discard: true);

        _dormantGaugeRegistration?.Dispose();
        _metrics?.Dispose();
    }

    /// <summary>
    /// Await the queue to be depleted.
    /// </summary>
    /// <param name="periodNum">Optional amount of times it will check the queue.</param>
    /// <param name="periodDelay">Optional time in ms it will wait after each check.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// This method will block until the queue is depleted. This is useful for testing purposes.
    /// It is not exposed on the interface as it is not intended for production use.
    /// </remarks>
    public async Task AwaitQueueDepletion(int periodNum = 10, int periodDelay = 10)
    {
        await Task.Run(async () =>
        {
            if (Debugger.IsAttached)
            {
                while (_pendingItems > 0)
                {
                    await Task.Delay(periodDelay);
                }

                if (Volatile.Read(ref _pendingItems) == 0) return;

                await _queueEmptyEvent.WaitAsync();
            }
            else
            {
                var count = periodNum;
                while (_pendingItems > 0)
                {
                    await Task.Delay(periodDelay);
                    if (--count == 0)
                    {
                        break;
                    }
                }

                // Nothing was admitted (a batch spilled while stopping never enters the queue), so there is nothing to deplete.
                if (Volatile.Read(ref _pendingItems) == 0) return;

                await _queueEmptyEvent.WaitAsync().WaitAsync(TimeSpan.FromMilliseconds(_queueDepletionWaitTimeoutMs), TimeProvider.System);
            }
        });
    }

    /// <summary>
    /// Moves the observers a batch was meant for to catch-up, because the batch cannot be queued.
    /// </summary>
    /// <remarks>
    /// Observers the batch does not match never needed it, so they stay subscribed and live: a full queue does not
    /// cost an observer that was keeping up its place.
    /// </remarks>
    /// <param name="batch">The batch that could not be queued.</param>
    /// <param name="reason">Why the observers are spilled, one of <see cref="AppendedEventsQueueSpillReasons"/>.</param>
    internal void SpillSubscribersMatchingToCatchup(AppendedEvent[] batch, string reason = AppendedEventsQueueSpillReasons.QueueFull)
    {
        var batchEventTypes = DistinctEventTypes(batch, out var hasRedaction);
        List<ObserverKey> observerKeys;
        List<(ObserverKey ObserverKey, IReadOnlyList<AppendedEvent> Events)> discarded = [];
        lock (_subscriptionsLock)
        {
            observerKeys = [];
            foreach (var subscription in _subscriptions.ToArray())
            {
                if (!MayMatch(subscription, batchEventTypes, hasRedaction))
                {
                    continue;
                }

                var matching = GetFilteredEvents(batch, subscription);
                if (matching.Count == 0)
                {
                    continue;
                }

                _subscriptions.Remove(subscription);
                CloseLane(subscription.ObserverKey, reportDiscarded: true);
                observerKeys.Add(subscription.ObserverKey);
                discarded.Add((subscription.ObserverKey, matching));
            }
        }

        if (observerKeys.Count == 0)
        {
            return;
        }

        _logger.SpillingToCatchup(observerKeys.Count);
        foreach (var observerKey in observerKeys)
        {
            StartCatchupTrigger(observerKey);
            ReportSpill(observerKey, reason);
        }

        foreach (var (observerKey, events) in discarded)
        {
            _ = NotifyDiscardedLiveDeliveries(_grainFactory.GetGrain<IObserver>(observerKey), observerKey, events);
        }
    }

    static bool MatchesFilters(AppendedEventsQueueObserverSubscription subscription, AppendedEvent @event)
    {
        return subscription.Filters?.Matches(@event) ?? true;
    }

    static bool MatchesSubscription(AppendedEventsQueueObserverSubscription subscription, AppendedEvent @event, FrozenSet<EventTypeId>? eventTypeIds = null)
    {
        eventTypeIds ??= subscription.EventTypeIdSet;
        if (!subscription.AllEventTypes && !eventTypeIds.Contains(@event.Context.EventType.Id))
        {
            return false;
        }

        if (!MatchesFilters(subscription, @event))
        {
            return false;
        }

        if (@event.Context.EventType.Id == GlobalEventTypes.Redaction && !subscription.AllEventTypes)
        {
            return IsRedactionForSubscribedEventType(@event, eventTypeIds);
        }

        return true;
    }

    static bool IsRedactionForSubscribedEventType(AppendedEvent @event, FrozenSet<EventTypeId> subscribedEventTypeIds)
    {
        if (@event.Content is not IDictionary<string, object?> contentDict || !contentDict.TryGetValue("originalEventType", out var originalEventTypeObj))
        {
            return false;
        }

        var originalEventTypeId = originalEventTypeObj?.ToString();
        return originalEventTypeId is not null && subscribedEventTypeIds.Contains(new EventTypeId(originalEventTypeId));
    }

    /// <summary>
    /// Orders events by sequence number, keeping the order of events that share one.
    /// </summary>
    /// <param name="events">The events to order.</param>
    /// <returns>The events themselves when they are already in order; otherwise a sorted copy.</returns>
    static List<AppendedEvent> SortBySequenceNumber(List<AppendedEvent> events)
    {
        // Appends arrive in sequence order, so the batch is usually sorted already. When it is not, the sort is stable:
        // events sharing a sequence number keep the order they were enqueued in.
        var inOrder = true;
        for (var index = 1; index < events.Count && inOrder; index++)
        {
            inOrder = events[index].Context.SequenceNumber >= events[index - 1].Context.SequenceNumber;
        }

        return inOrder ? events : events.OrderBy(@event => @event.Context.SequenceNumber).ToList();
    }

    /// <summary>
    /// Gets the distinct event types in a batch.
    /// </summary>
    /// <param name="events">The events of the batch.</param>
    /// <param name="hasRedaction">Whether the batch holds a redaction, which stands in for the event type it redacted.</param>
    /// <returns>The distinct event type identifiers.</returns>
    static HashSet<EventTypeId> DistinctEventTypes(IReadOnlyList<AppendedEvent> events, out bool hasRedaction)
    {
        var eventTypes = new HashSet<EventTypeId>();
        foreach (var @event in events)
        {
            eventTypes.Add(@event.Context.EventType.Id);
        }

        hasRedaction = eventTypes.Contains(GlobalEventTypes.Redaction);
        return eventTypes;
    }

    /// <summary>
    /// Cheaply rules out a subscription that cannot match any event of a batch.
    /// </summary>
    /// <param name="subscription">The subscription to test.</param>
    /// <param name="batchEventTypes">The distinct event types of the batch.</param>
    /// <param name="hasRedaction">Whether the batch holds a redaction.</param>
    /// <returns>False when no event of the batch can match; otherwise true.</returns>
    static bool MayMatch(AppendedEventsQueueObserverSubscription subscription, HashSet<EventTypeId> batchEventTypes, bool hasRedaction)
    {
        if (subscription.AllEventTypes || hasRedaction)
        {
            return true;
        }

        var eventTypeIds = subscription.EventTypeIdSet;
        foreach (var eventTypeId in batchEventTypes)
        {
            if (eventTypeIds.Contains(eventTypeId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the filtered events for a subscription.
    /// </summary>
    /// <param name="events">The events to filter.</param>
    /// <param name="subscription">The subscription to match events against.</param>
    /// <returns>The matching events; the batch itself when every event matches.</returns>
    static IReadOnlyList<AppendedEvent> GetFilteredEvents(
        IReadOnlyList<AppendedEvent> events,
        AppendedEventsQueueObserverSubscription subscription)
    {
        var eventTypeIds = subscription.EventTypeIdSet;
        var numberOfMatchingEvents = 0;
        foreach (var @event in events)
        {
            if (MatchesSubscription(subscription, @event, eventTypeIds))
            {
                numberOfMatchingEvents++;
            }
        }

        if (numberOfMatchingEvents == 0)
        {
            return [];
        }

        // Observers that want every event share the batch itself: it is never modified once routed.
        if (numberOfMatchingEvents == events.Count)
        {
            return events;
        }

        var matchingEvents = new AppendedEvent[numberOfMatchingEvents];
        var next = 0;
        foreach (var @event in events)
        {
            if (MatchesSubscription(subscription, @event, eventTypeIds))
            {
                matchingEvents[next++] = @event;
            }
        }

        return matchingEvents;
    }

#pragma warning disable RCS1075 // Telemetry failures are deliberately swallowed: they must never replace the spill or delivery they observe
    static void Observe(Action telemetry)
    {
        try
        {
            telemetry();
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Observation only.
        }
    }
#pragma warning restore RCS1075

    static int CountPartitionRuns(IReadOnlyList<AppendedEvent> sorted)
    {
        var runs = sorted.Count > 0 ? 1 : 0;
        for (var index = 1; index < sorted.Count; index++)
        {
            if (sorted[index].Context.EventSourceId != sorted[index - 1].Context.EventSourceId)
            {
                runs++;
            }
        }

        return runs;
    }

    static List<(EventSourceId Partition, AppendedEvent[] Events)> SplitIntoPartitionRuns(IReadOnlyList<AppendedEvent> sorted)
    {
        List<(EventSourceId Partition, AppendedEvent[] Events)> runs = [];
        var index = 0;
        while (index < sorted.Count)
        {
            var partition = sorted[index].Context.EventSourceId;
            var start = index;
            while (index < sorted.Count && sorted[index].Context.EventSourceId == partition)
            {
                index++;
            }

            var run = new AppendedEvent[index - start];
            for (var offset = 0; offset < run.Length; offset++)
            {
                run[offset] = sorted[start + offset];
            }

            runs.Add((partition, run));
        }

        return runs;
    }

    static int CountRunsUpTo(
        AppendedEventsQueueObserverSubscription subscription,
        List<(EventSourceId Partition, AppendedEvent[] Events)> runs,
        int limit)
    {
        var count = 0;
        foreach (var (_, runEvents) in runs)
        {
            foreach (var @event in runEvents)
            {
                if (!MatchesSubscription(subscription, @event))
                {
                    continue;
                }

                if (++count >= limit)
                {
                    return count;
                }

                break;
            }
        }

        return count;
    }

    AppendedEventsQueueObserverSubscription[] GetSubscriptionsSnapshot()
    {
        lock (_subscriptionsLock)
        {
            return [.. _subscriptions];
        }
    }

    void StartQueueHandler()
    {
        if (_isDisposed)
        {
            return;
        }

        _queueTask = DetachedExecution.Start(() => _taskFactory.Run(QueueHandler));
    }

    async Task QueueHandler()
    {
        try
        {
            while (await _channel.Reader.WaitToReadAsync())
            {
                if (_isDisposed)
                {
                    return;
                }

                _queueEmptyEvent.Reset();

                // Coalesce the queued backlog: drain up to MaxCoalescedBatchesPerDispatch batches and dispatch them as
                // one unit, turning a burst of single-event appends into one Handle call per partition instead of many.
                List<AppendedEvent> coalesced = [];
                var batchesDrained = 0;
                while (batchesDrained < MaxCoalescedBatchesPerDispatch && _channel.Reader.TryRead(out var events))
                {
                    coalesced.AddRange(events);
                    batchesDrained++;
                }

                if (batchesDrained == 0)
                {
                    continue;
                }

                Interlocked.Add(ref _channelEvents, -coalesced.Count);

                var routingTable = await GetShadowRoutingTable();

                try
                {
                    if (!_isResetting)
                    {
                        Route(coalesced, batchesDrained, routingTable);
                        _metrics?.EventsHandled(coalesced.Count);
                    }
                }
                catch (Exception ex)
                {
                    // Log and move on — the observer's own partition-failure and catchup mechanism handles recovery.
                    // Retrying here would cause an unbounded tight loop that exhausts memory.
                    _logger.NotifyingObserversFailed(ex);
                    _metrics?.EventsHandlingFailures();
                }

                if (Interlocked.Add(ref _pendingItems, -batchesDrained) == 0)
                {
                    _queueEmptyEvent.Set();
                }
            }
        }
        catch (Exception exception)
        {
            _logger.QueueHandlerFailed(exception);
        }
    }

    /// <summary>
    /// Routes a coalesced batch to the lane of every observer it holds events for, without waiting for any of them.
    /// </summary>
    /// <param name="events">The coalesced events.</param>
    /// <param name="batches">The number of queued batches the events came from.</param>
    /// <param name="routingTable">The silo-local routing table to compare the matching with, or null to compare nothing.</param>
    void Route(List<AppendedEvent> events, int batches, Observation.ObserverRouting.ObserverRoutingTable? routingTable = null)
    {
        var sorted = SortBySequenceNumber(events);

        // An observer whose share of this batch alone would cost too many sequential Handle calls is moved to catch-up
        // before anything is routed to it, so its cursor can never pass an event it skipped.
        var spilled = SpillFragmentedSubscriptions(sorted);
        var batchEventTypes = DistinctEventTypes(sorted, out var hasRedaction);
        var subscriptions = GetSubscriptionsSnapshot();
        foreach (var subscription in subscriptions)
        {
            if (spilled.Contains(subscription.ObserverKey) || !MayMatch(subscription, batchEventTypes, hasRedaction))
            {
                continue;
            }

            var matching = GetFilteredEvents(sorted, subscription);
            if (matching.Count > 0)
            {
                RouteToLane(subscription, matching, batches);
            }
        }

        if (routingTable is not null)
        {
            CompareWithRoutingTable(routingTable, subscriptions, batchEventTypes);
            RingUnsubscribedObservers(routingTable, subscriptions, batchEventTypes);
        }
    }

    void RouteToLane(AppendedEventsQueueObserverSubscription subscription, IReadOnlyList<AppendedEvent> events, int batches)
    {
        var observerKey = subscription.ObserverKey;
        lock (_subscriptionsLock)
        {
            // The subscription may have been removed or replaced since the snapshot was taken.
            if (_isDisposed || _isResetting || !_subscriptions.Exists(candidate => ReferenceEquals(candidate, subscription)))
            {
                return;
            }

            if (!_lanes.TryGetValue(observerKey, out var lane) || lane.IsClosed)
            {
                // Resolved once, under the lock, rather than for every partition run.
                var observer = _grainFactory.GetGrain<IObserver>(observerKey);
                _retiredLanes.TryGetValue(observerKey, out var retired);
                lane = new AppendedEventsQueueObserverLane(subscription, observer, DeliverVerifiedLiveEvents, LaneSettled, LaneFailed, work => _taskFactory.Run(work), retired, LaneDiscarded);
                _lanes[observerKey] = lane;
            }

            // A re-subscription keeps the lane and what it holds; it delivers on behalf of the current subscription.
            lane.Subscription = subscription;

            if ((_laneCapacity > 0 && lane.PendingBatches + batches > _laneCapacity) ||
                (_laneEventCapacity > 0 && lane.PendingEvents + events.Count > _laneEventCapacity))
            {
                // The lane's own backlog is reported by the lane as it drops it; the events that were being routed are reported here.
                if (SpillLaggingSubscriptionToCatchup(subscription))
                {
                    _ = NotifyDiscardedLiveDeliveries(lane.Observer, observerKey, events);
                }

                Observe(() => _metrics?.EventsSpilledToCatchup(events.Count));
                return;
            }

            // Counted before the queue settles the batches it drained, so the queue never looks empty in between.
            Interlocked.Add(ref _pendingItems, batches);
            if (!lane.TryRoute(events, batches))
            {
                LaneSettled(batches);
            }
        }
    }

    /// <summary>
    /// Delivers one observer's events in consecutive same-partition runs, in sequence order. Never across partitions
    /// in parallel: handling a higher-numbered partition first would advance the observer's NextEventSequenceNumber
    /// past lower-numbered events from another partition and drop them.
    /// </summary>
    /// <param name="lane">The <see cref="AppendedEventsQueueObserverLane"/> of the observer.</param>
    /// <param name="events">The events, in sequence order.</param>
    /// <param name="verifiedSubscription">The subscription that passed live-start verification.</param>
    /// <returns>The undispatched events not already reported by a spill.</returns>
    async Task<IReadOnlyList<AppendedEvent>> DeliverToObserver(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events, AppendedEventsQueueObserverSubscription verifiedSubscription)
    {
        var runs = SplitIntoPartitionRuns(events);
        var deliversPages = await DeliversPages(lane);
        if (!deliversPages && runs.Count > MaxPartitionRunsPerLiveDispatch && await SpillLaneToCatchup(lane, events, AppendedEventsQueueSpillReasons.FragmentedBacklog))
        {
            return [];
        }

        if (_isResetting || lane.IsClosed)
        {
            return events;
        }

        if (_liveDeliveryAdmission?.TryEnter() == false)
        {
            // A saturated gate must never block work a permit holder may be awaiting (a reactor waiting on another observer).
            // A successful spill already reported these events. If the lane was closed concurrently, report them at the caller.
            return await SpillLaneToCatchup(lane, events, AppendedEventsQueueSpillReasons.AdmissionSaturated) ? [] : events;
        }

        try
        {
            return await CanDispatchAdmittedDelivery(lane, events, verifiedSubscription)
                ? await DispatchLiveDelivery(lane, runs, deliversPages)
                : events;
        }
        finally
        {
            _liveDeliveryAdmission?.Release();
        }
    }

    async Task<bool> CanDispatchAdmittedDelivery(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events, AppendedEventsQueueObserverSubscription verifiedSubscription)
    {
        // The lane may have been retargeted while waiting for admission. Its replacement must prove its own live start.
        var verified = ReferenceEquals(verifiedSubscription, CurrentSubscriptionOf(lane)) || await VerifyLiveStart(lane, events) is not null;
        return verified && !_isResetting && !lane.IsClosed;
    }

    async Task<IReadOnlyList<AppendedEvent>> DispatchLiveDelivery(AppendedEventsQueueObserverLane lane, List<(EventSourceId Partition, AppendedEvent[] Events)> runs, bool deliversPages)
    {
        if (deliversPages && runs.Count > 1)
        {
            try
            {
                await DispatchPage(lane.Observer, runs, CurrentSubscriptionOf(lane));
            }
            catch (Exception ex)
            {
                // DispatchPage has spilled the subscription, which closes the lane.
                LaneFailed(ex);
            }

            return [];
        }

        for (var index = 0; index < runs.Count; index++)
        {
            // A spill or unsubscribe closes the lane: nothing after a hole may reach the observer.
            if (_isResetting || lane.IsClosed)
            {
                return [.. runs.Skip(index).SelectMany(run => run.Events)];
            }

            try
            {
                var (partition, partitionEvents) = runs[index];
                await Dispatch(lane.Observer, partition, partitionEvents, CurrentSubscriptionOf(lane));
            }
            catch (Exception ex)
            {
                // Dispatch has spilled the subscription, which closes the lane for the runs after this one.
                LaneFailed(ex);
            }
        }

        return [];
    }

    /// <summary>
    /// Gets whether the observer of a lane takes a page spanning partitions in one call. The answer is asked of the observer once.
    /// </summary>
    /// <param name="lane">The <see cref="AppendedEventsQueueObserverLane"/> of the observer.</param>
    /// <returns>True if the observer delivers pages; otherwise false.</returns>
    async Task<bool> DeliversPages(AppendedEventsQueueObserverLane lane)
    {
        var key = CurrentSubscriptionOf(lane).ObserverKey;
        if (_pageObservers.TryGetValue(key, out var known))
        {
            return known;
        }

        try
        {
            var delivers = (await lane.Observer.GetSubscription()).DeliversPartitionPages;
            _pageObservers[key] = delivers;
            return delivers;
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            return false;
        }
    }

    async Task DispatchPage(IObserver observer, List<(EventSourceId Partition, AppendedEvent[] Events)> runs, AppendedEventsQueueObserverSubscription subscription)
    {
        try
        {
            await observer.HandlePage([.. runs.Select(run => new ObserverPartitionBatch(run.Partition, run.Events))]);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            foreach (var (partition, events) in runs)
            {
                ReportSuspectedUndeliveredEvents(partition, events, subscription.ObserverKey);
            }

            SpillFailedSubscriptionToCatchup(subscription, [.. runs.SelectMany(_ => _.Events)]);
            throw;
        }
    }

    AppendedEventsQueueObserverSubscription CurrentSubscriptionOf(AppendedEventsQueueObserverLane lane)
    {
        lock (_subscriptionsLock)
        {
            return lane.Subscription;
        }
    }

    void LaneSettled(int batches)
    {
        if (Interlocked.Add(ref _pendingItems, -batches) == 0)
        {
            _queueEmptyEvent.Set();
        }
    }

    void LaneFailed(Exception exception)
    {
        _logger.NotifyingObserversFailed(exception);
        _metrics?.EventsHandlingFailures();
    }

    /// <summary>
    /// Closes an observer's lane, discarding what it has not delivered yet. Must be called holding the subscriptions lock.
    /// </summary>
    /// <param name="observerKey">The <see cref="ObserverKey"/> of the observer.</param>
    /// <param name="reportDiscarded">Whether the observer is told about the routed deliveries the lane drops, as when it is spilled to catch-up.</param>
    void CloseLane(ObserverKey observerKey, bool reportDiscarded = false)
    {
        if (_lanes.Remove(observerKey, out var lane))
        {
            lane.Close(reportDiscarded);
            RememberRetiredLane(observerKey, lane.Completion);
        }
    }

    /// <summary>
    /// Remembers a closed lane until it has settled, so a lane created for the same observer waits for it.
    /// </summary>
    /// <param name="observerKey">The <see cref="ObserverKey"/> of the observer.</param>
    /// <param name="completion">The task that completes when the closed lane has settled.</param>
    void RememberRetiredLane(ObserverKey observerKey, Task completion)
    {
        if (completion.IsCompleted)
        {
            return;
        }

        // A lane created for the same observer meanwhile waits for this one, so the observer is never delivered to by
        // two lanes at once; the entry goes once the retired lane has settled.
        _retiredLanes[observerKey] = completion;
        _ = completion.ContinueWith(
            _ =>
            {
                lock (_subscriptionsLock)
                {
                    if (_retiredLanes.TryGetValue(observerKey, out var current) && ReferenceEquals(current, completion))
                    {
                        _retiredLanes.Remove(observerKey);
                    }
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>
    /// Stops every lane.
    /// </summary>
    /// <param name="discard">True to discard what the lanes have not delivered yet; false to let them drain.</param>
    /// <returns>The lanes' completions.</returns>
    Task[] StopLanes(bool discard)
    {
        lock (_subscriptionsLock)
        {
            var lanes = _lanes.Values.ToArray();
            foreach (var lane in lanes)
            {
                if (discard)
                {
                    lane.Close();
                }
                else
                {
                    lane.Complete();
                }
            }

            if (discard)
            {
                _lanes.Clear();
            }

            return [.. lanes.Select(lane => lane.Completion)];
        }
    }

    /// <summary>
    /// Relieves one observer that has fallen too far behind: removes its subscription, discards its lane and drives it
    /// through its catch-up path, which re-reads what it missed from its persisted cursor. The other observers on the
    /// queue are not affected. Must be called holding the subscriptions lock.
    /// </summary>
    /// <param name="subscription">The lagging <see cref="AppendedEventsQueueObserverSubscription"/>.</param>
    /// <param name="reason">Why the observer needs catch-up.</param>
    bool SpillLaggingSubscriptionToCatchup(AppendedEventsQueueObserverSubscription subscription, string reason = AppendedEventsQueueSpillReasons.LaggingBacklog)
    {
        if (_subscriptions.RemoveAll(candidate => ReferenceEquals(candidate, subscription)) == 0)
        {
            return false;
        }

        CloseLane(subscription.ObserverKey, reportDiscarded: true);
        StartCatchupTrigger(subscription.ObserverKey);
        Observe(() => _logger.SpillingLaggingObserverToCatchup(subscription.ObserverKey));
        ReportSpill(subscription.ObserverKey, reason);
        return true;
    }

    /// <summary>
    /// Relieves back-pressure without blocking the append: removes the queue's live subscriptions and drives each
    /// affected observer through its catch-up path. Removing the subscriptions guarantees the consumer delivers no
    /// further live batches to those observers, so their next-event-sequence-number cannot advance past the skipped
    /// range; catch-up then recovers from that persisted cursor by re-reading the missed events from the log, and each
    /// observer re-subscribes once it has caught up. Coarse by design — a burst that fills one queue spills every
    /// observer sharing it — but safe: an extra catch-up is idempotent, whereas a dropped live delivery would lose
    /// events silently.
    /// </summary>
    void SpillSubscribersToCatchup()
    {
        ObserverKey[] observerKeys;
        lock (_subscriptionsLock)
        {
            if (_subscriptions.Count == 0)
            {
                return;
            }

            observerKeys = _subscriptions.Select(subscription => subscription.ObserverKey).ToArray();
            _subscriptions.Clear();
            foreach (var observerKey in observerKeys)
            {
                CloseLane(observerKey);
            }
        }

        _logger.SpillingToCatchup(observerKeys.Length);
        foreach (var observerKey in observerKeys)
        {
            StartCatchupTrigger(observerKey);
            ReportSpill(observerKey, AppendedEventsQueueSpillReasons.QueueFull);
        }
    }

    HashSet<ObserverKey> SpillFragmentedSubscriptions(IReadOnlyList<AppendedEvent> sorted)
    {
        var spilled = new HashSet<ObserverKey>();

        // A subscription cannot have more runs than the batch has, so most dispatches skip the scan entirely.
        if (CountPartitionRuns(sorted) <= MaxPartitionRunsPerLiveDispatch)
        {
            return spilled;
        }

        var runs = SplitIntoPartitionRuns(sorted);
        foreach (var subscription in GetSubscriptionsSnapshot())
        {
            // An observer that takes pages is not slowed down by many partitions in one dispatch.
            if (_pageObservers.TryGetValue(subscription.ObserverKey, out var deliversPages) && deliversPages)
            {
                continue;
            }

            if (CountRunsUpTo(subscription, runs, MaxPartitionRunsPerLiveDispatch + 1) > MaxPartitionRunsPerLiveDispatch &&
                SpillFragmentedSubscriptionToCatchup(subscription, GetFilteredEvents(sorted, subscription)))
            {
                spilled.Add(subscription.ObserverKey);
            }
        }

        return spilled;
    }

    bool SpillFragmentedSubscriptionToCatchup(AppendedEventsQueueObserverSubscription subscription, IReadOnlyList<AppendedEvent> events)
    {
        if (!TrySpillSubscriptionToCatchup(subscription))
        {
            return false;
        }

        _ = NotifyDiscardedLiveDeliveries(_grainFactory.GetGrain<IObserver>(subscription.ObserverKey), subscription.ObserverKey, events);

        Observe(() => _logger.SpillingFragmentedObserverToCatchup(subscription.ObserverKey, MaxPartitionRunsPerLiveDispatch));
        ReportSpill(subscription.ObserverKey, AppendedEventsQueueSpillReasons.FragmentedBacklog);
        return true;
    }

    /// <summary>
    /// Spills the observer a lane delivers for to catch-up because its live events cannot be delivered now, and tells the
    /// observer which events were discarded so no later cursor move can erase them.
    /// </summary>
    /// <remarks>
    /// The lane's current subscription is selected and removed under one lock: a <c language="csharp">Subscribe</c> may have retargeted the lane
    /// since the delivery read it, and spilling a stale subscription would leave the new one live with a gap in front of it.
    /// </remarks>
    /// <param name="lane">The <see cref="AppendedEventsQueueObserverLane"/> whose delivery is discarded.</param>
    /// <param name="events">The discarded events, in sequence order.</param>
    /// <param name="reason">Why the observer is spilled, one of <see cref="AppendedEventsQueueSpillReasons"/>.</param>
    /// <returns>True if the observer was spilled; false if the queue is stopping or the lane was already closed, in which case that closure owns the recovery.</returns>
    Task<bool> SpillLaneToCatchup(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events, string reason)
    {
        AppendedEventsQueueObserverSubscription subscription;
        lock (_subscriptionsLock)
        {
            if (_isDisposed || _isResetting || lane.IsClosed)
            {
                return Task.FromResult(false);
            }

            subscription = lane.Subscription;
            _subscriptions.RemoveAll(candidate => ReferenceEquals(candidate, subscription));
            CloseLane(subscription.ObserverKey, reportDiscarded: true);
            StartCatchupTrigger(subscription.ObserverKey);
        }

        if (reason == AppendedEventsQueueSpillReasons.AdmissionSaturated)
        {
            Observe(() => _logger.SpillingSaturatedObserverToCatchup(subscription.ObserverKey));
        }
        else
        {
            Observe(() => _logger.SpillingFragmentedObserverToCatchup(subscription.ObserverKey, MaxPartitionRunsPerLiveDispatch));
        }

        ReportSpill(subscription.ObserverKey, reason);

        // Not awaited and not tracked: the call does not interleave, so it can queue behind whatever the observer is doing,
        // and neither the lane's loop nor reset/dispose may wait on that. Its failures are contained inside.
        _ = NotifyDiscardedLiveDeliveries(lane.Observer, subscription.ObserverKey, events);
        return Task.FromResult(true);
    }

    void LaneDiscarded(AppendedEventsQueueObserverLane lane, IReadOnlyList<AppendedEvent> events)
    {
        if (_isDisposed || _isResetting)
        {
            return;
        }

        _ = NotifyDiscardedLiveDeliveries(lane.Observer, lane.ObserverKey, events);
    }

    async Task NotifyDiscardedLiveDeliveries(IObserver observer, ObserverKey observerKey, IReadOnlyList<AppendedEvent> events)
    {
        var discarded = events
            .GroupBy(_ => _.Context.EventSourceId)
            .Select(group => new DiscardedLiveDelivery(group.Key, group.Min(_ => _.Context.SequenceNumber)!, group.Max(_ => _.Context.SequenceNumber)!))
            .ToArray();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await observer.LiveDeliveriesDiscarded(discarded);
                return;
            }
            catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
            {
                if (attempt >= _discardNoticeRetryDelays.Length || !await WaitBeforeNextDiscardNotice(_discardNoticeRetryDelays[attempt]))
                {
                    // The catch-up trigger still re-reads from the persisted cursor. An event the cursor has already passed is not read
                    // again by that, so say which ones they are.
                    foreach (var delivery in discarded)
                    {
                        Observe(() => _logger.DiscardedLiveDeliveriesNotNotified(observerKey, delivery.Partition, delivery.First, ex));
                    }

                    return;
                }
            }
        }
    }

    async Task<bool> WaitBeforeNextDiscardNotice(TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay, CatchupTimeProvider, _catchupCancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    bool TrySpillSubscriptionToCatchup(AppendedEventsQueueObserverSubscription subscription)
    {
        lock (_subscriptionsLock)
        {
            if (_isDisposed || _isResetting)
            {
                return false;
            }

            // Remove by identity, as for a failed dispatch: a replacement subscription for the same observer must survive,
            // and then the caller must not skip it. A skip implies this subscription was removed and a catch-up trigger started.
            if (_subscriptions.RemoveAll(candidate => ReferenceEquals(candidate, subscription)) == 0)
            {
                return false;
            }

            CloseLane(subscription.ObserverKey, reportDiscarded: true);
            StartCatchupTrigger(subscription.ObserverKey);
        }

        return true;
    }

    /// <summary>
    /// Catches the matching observers up instead of delivering live once the kernel stop has begun. A batch that is not delivered
    /// live must not let an observer on a surviving silo see a later live batch as the next one: live handling moves its cursor
    /// past a gap.
    /// </summary>
    /// <param name="batch">The committed batch.</param>
    /// <returns>True if the stop has begun and the batch was spilled; false if it is to be delivered as usual.</returns>
    bool TrySpillWhileStopping(AppendedEvent[] batch)
    {
        if (!IsStopping || _isDisposed) return false;
        if (batch.Length > 0) SpillSubscribersMatchingToCatchup(batch, AppendedEventsQueueSpillReasons.StopBegun);
        return true;
    }

    void SpillFailedSubscriptionToCatchup(AppendedEventsQueueObserverSubscription subscription, AppendedEvent[] events)
    {
        lock (_subscriptionsLock)
        {
            // A reactivation may already have replaced this snapshot entry with an equal record. Remove by identity,
            // never by ObserverKey or record equality, so the new subscription is not accidentally dropped.
            if (_subscriptions.RemoveAll(candidate => ReferenceEquals(candidate, subscription)) == 0)
            {
                return;
            }

            CloseLane(subscription.ObserverKey);
            StartCatchupTrigger(subscription.ObserverKey);
        }

        _logger.DispatchFailedSpillingToCatchup(subscription.ObserverKey, events[0].Context.SequenceNumber, events[^1].Context.SequenceNumber);
        ReportSpill(subscription.ObserverKey, AppendedEventsQueueSpillReasons.DispatchFailed);
    }

    void StartCatchupTrigger(ObserverKey observerKey)
    {
        lock (_subscriptionsLock)
        {
            if (_isDisposed || _isResetting)
            {
                return;
            }

            // A trigger is already live for this observer: its CatchUp() call may have begun before this spill, so owe it
            // one more call instead of dropping the spill. Owed calls coalesce into a single rerun.
            if (_catchupTriggersByObserver.TryGetValue(observerKey, out var existing))
            {
                existing.Spills++;
                return;
            }

            var trigger = new CatchupTrigger();
            _catchupTriggersByObserver[observerKey] = trigger;
            _catchupTriggers.RemoveAll(task => task.IsCompleted);
            _catchupTriggers.Add(TriggerCatchup(observerKey, trigger));
        }
    }

    /// <summary>
    /// Starts catch-up without waiting for historical processing. Failures back off from 200 ms to five seconds;
    /// after two minutes an unthrottled warning and counter mark the prolonged outage, but retries never give up.
    /// Disposal/reset ends the trigger. If the silo dies, the observer's unchanged persisted cursor and the
    /// missed-event check on its next subscription provide durable recovery. There is at most one live trigger, and so one
    /// <c language="csharp">CatchUp()</c> call, per observer. A spill that lands while it is in flight re-runs it once, after the current call
    /// succeeds, so every spill is followed by a call that started after it.
    /// </summary>
    /// <param name="observerKey"><see cref="ObserverKey"/> of the spilled observer to recover.</param>
    /// <param name="trigger">The <see cref="CatchupTrigger"/> registered for the observer; this task owns it.</param>
    /// <returns>Awaitable task.</returns>
    async Task TriggerCatchup(ObserverKey observerKey, CatchupTrigger trigger)
    {
        try
        {
            while (true)
            {
                var observedSpills = await RetryCatchupUntilStarted(observerKey, trigger);

                // Check and release in one critical section: a spill either sees the entry (and bumps it, which this
                // check then sees) or finds it gone and starts a new trigger.
                lock (_subscriptionsLock)
                {
                    if (trigger.Spills == observedSpills)
                    {
                        ReleaseCatchupTrigger(observerKey, trigger);
                        return;
                    }
                }

                Observe(() => _logger.CatchupRequestedAgain(observerKey));
            }
        }
        catch (OperationCanceledException) when (_catchupCancellationToken.IsCancellationRequested)
        {
            _logger.SpillCatchupTriggerAbandonedOnDispose(observerKey);
        }
        finally
        {
            lock (_subscriptionsLock)
            {
                ReleaseCatchupTrigger(observerKey, trigger);
            }
        }
    }

    void ReleaseCatchupTrigger(ObserverKey observerKey, CatchupTrigger trigger)
    {
        // Only this task's own entry: a newer trigger registered after this one released must survive.
        if (_catchupTriggersByObserver.TryGetValue(observerKey, out var current) && ReferenceEquals(current, trigger))
        {
            _catchupTriggersByObserver.Remove(observerKey);
        }
    }

    async Task<int> RetryCatchupUntilStarted(ObserverKey observerKey, CatchupTrigger trigger)
    {
        var clock = CatchupTimeProvider;
        var started = clock.GetTimestamp();
        var delay = _catchupTriggerRetryBaseDelay;
        var warned = false;
        for (var attempt = 1; ; attempt++)
        {
            _catchupCancellationToken.ThrowIfCancellationRequested();

            // Snapshot before the call: only spills that land after this point are not covered by it.
            int observedSpills;
            lock (_subscriptionsLock)
            {
                observedSpills = trigger.Spills;
            }

            try
            {
                var observer = _grainFactory.GetGrain<IObserver>(observerKey);
                await observer.CatchUp();
                return observedSpills;
            }
            catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
            {
                var exceededBudget = !warned && clock.GetElapsedTime(started) >= _catchupTriggerWarningBudget;
                ReportCatchupTriggerFailure(observerKey, attempt, ex, exceededBudget);
                warned |= exceededBudget;
            }

            await Task.Delay(delay, clock, _catchupCancellationToken);
            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, _catchupTriggerRetryMaxDelay.Ticks));
        }
    }

#pragma warning disable RCS1075 // Telemetry must not strand a spilled observer by stopping retries
    void ReportSpill(ObserverKey observerKey, string reason) =>
        Observe(() => _metrics?.ObserverSpilledToCatchup(observerKey.ObserverId, reason));

    void ReportCatchupTriggerFailure(ObserverKey observerKey, int attempt, Exception exception, bool exceededBudget)
    {
        try
        {
            if (exceededBudget)
            {
                _logger.SpillCatchupTriggerBudgetExceeded(observerKey);
            }
            _logger.SpillCatchupTriggerFailed(observerKey, attempt, exception);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Observation only.
        }

        try
        {
            if (exceededBudget)
            {
                _metrics?.CatchupTriggerBudgetExceeded();
            }
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Observation only.
        }
    }
#pragma warning restore RCS1075

    async Task Dispatch(IObserver observer, EventSourceId partition, AppendedEvent[] events, AppendedEventsQueueObserverSubscription subscription)
    {
        try
        {
            await observer.Handle(partition, events);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            ReportSuspectedUndeliveredEvents(partition, events, subscription.ObserverKey);
            SpillFailedSubscriptionToCatchup(subscription, events);
            throw;
        }
    }

    /// <summary>
    /// Counts and logs events whose dispatch to an observer failed. The queue cannot tell whether the observer got to
    /// handle them, so they are only suspected to be undelivered. A failure of this telemetry never replaces the
    /// failure being reported.
    /// </summary>
    /// <param name="partition">The partition of the events.</param>
    /// <param name="events">The events whose dispatch failed.</param>
    /// <param name="observerKey">The <see cref="ObserverKey"/> of the observer.</param>
#pragma warning disable RCS1075 // Telemetry failures are deliberately swallowed: they must never replace the dispatch failure being reported
    void ReportSuspectedUndeliveredEvents(EventSourceId partition, AppendedEvent[] events, ObserverKey observerKey)
    {
        try
        {
            _metrics?.EventsSuspectedUndelivered(events.Length, observerKey.ObserverId);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Observation only.
        }

        try
        {
            if (!_suspectedUndeliveredLimiter.TryAdmit(out var suppressed))
            {
                return;
            }

            if (suppressed > 0)
            {
                _logger.SuspectedUndeliveredWarningsSuppressed(suppressed, _suspectedUndeliveredLimiter.WindowSeconds);
            }

            _logger.SuspectedUndeliveredEvents(events.Length, events[0].Context.SequenceNumber, events[^1].Context.SequenceNumber, partition, observerKey);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // Observation only.
        }
    }
#pragma warning restore RCS1075

    /// <summary>
    /// The live catch-up trigger of one spilled observer. Only read and written under <c language="csharp">_subscriptionsLock</c>.
    /// </summary>
    sealed class CatchupTrigger
    {
        /// <summary>
        /// Gets or sets how many spills joined this trigger while it was live.
        /// </summary>
        public int Spills { get; set; }
    }
}
