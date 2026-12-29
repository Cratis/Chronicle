// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Metrics;
using Cratis.Monads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Represents a step in a replay job that handles events in global event-sequence order.
/// </summary>
/// <param name="state"><see cref="IPersistentState{TState}"/> for managing state of the job step.</param>
/// <param name="throttle">The <see cref="IJobStepThrottle"/> for limiting parallel execution.</param>
/// <param name="storage"><see cref="IStorage"/> for accessing storage for the cluster.</param>
/// <param name="eventCompliance"><see cref="IEventCompliance"/> for decrypting PII event content before dispatching to subscribers.</param>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for resolving subscriber grains off the activation thread.</param>
/// <param name="subscriberSelector"><see cref="IObserverSubscriberSelector"/> for selecting which connected client instance to deliver to.</param>
/// <param name="configurationProvider"><see cref="IConfigurationForObserverProvider"/> for getting the observer's subscriber timeout.</param>
/// <param name="observerServiceClient">The client that confirms buffered writes on every silo.</param>
/// <param name="options">The kernel configuration.</param>
/// <param name="logger">The logger.</param>
/// <param name="eventGenerationRelease">The pinned generation release boundary.</param>
/// <param name="timeProvider">The delivery fence clock.</param>
/// <param name="observerMeter">The <see cref="IMeter{T}"/> the observer metrics are recorded with.</param>
public partial class HandleEventsForObserver(
    [PersistentState(nameof(JobStepState), Choreography.WellKnownGrainStorageProviders.JobSteps)]
    IPersistentState<HandleEventsForObserverState> state,
    IJobStepThrottle throttle,
    IStorage storage,
    IEventCompliance eventCompliance,
    IGrainFactory grainFactory,
    IObserverSubscriberSelector subscriberSelector,
    IConfigurationForObserverProvider configurationProvider,
    IObserverServiceClient observerServiceClient,
    IOptions<ChronicleOptions> options,
    ILogger<HandleEventsForObserver> logger,
    IEventGenerationRelease? eventGenerationRelease = null,
    TimeProvider? timeProvider = null,
    [FromKeyedServices(WellKnown.MeterName)] IMeter<Observer>? observerMeter = null) : JobStep<HandleEventsForObserverArguments, HandleEventsForPartitionResult, HandleEventsForObserverState>(state, throttle, logger), IHandleEventsForObserver
{
    const string SubscriberDisconnected = "Subscriber is disconnected";

    readonly IOptions<ChronicleOptions> _options = options;
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    readonly SemaphoreSlim _flushGate = new(1, 1);
    TimeSpan _abandonedDeliveryHold;
    PageBounds _legacyCallBounds = PageBounds.Unbounded;
    ISubscriberCallTelemetry? _subscriberCallTelemetry;
    SubscriberCallMeasurement _subscriberCallMeasurement;
    DeliveryFenceContext? _deliveryFence;
    bool _stepClosed;
    bool _partitionFailedInSweep;
    ObservationOrigin _origin = ObservationOrigin.CatchUp;
    IEventSequenceStorage? _eventSequenceStorage;
    bool _subscriberSubjectResolved;
    IObserver _observer = null!;
    ObserverSubscription _subscription = ObserverSubscription.Unsubscribed;
    Dictionary<EventType, EventTypeSchema> _eventTypeSchemas = [];
    IEventTypesStorage? _eventTypes;
    EventType[] _generationPins = [];
    EventStoreName _generationEventStore = EventStoreName.NotSet;

    int _pageLimit;
    EventSequenceNumber _lastHandled = EventSequenceNumber.Unavailable;
    EventSequenceNumber _lastDurableCheckpoint = EventSequenceNumber.Unavailable;
    JobStepCheckpointDebounce _durableCheckpoints = new(1);
    IReadOnlyDictionary<SiloAddress, Guid[]>? _bulkWindowPin;
    DateTimeOffset? _bulkWindowPinnedAt;
    Exception? _checkpointFailure;
    ReplayHandledEventsPage? _replayReports;
    ObserverObservationMetrics? _metrics;

    /// <summary>
    /// Gets or sets how long to wait before a handling attempt that timed out is made again. Exposed for testing.
    /// </summary>
    internal TimeSpan TransientRetryDelay { get; set; } = TransientTimeouts.DefaultRetryDelay;

    /// <summary>
    /// Gets or sets the most events one subscriber call may carry. Exposed for testing.
    /// </summary>
    internal int MaxEventsPerBatch { get; set; } = BoundedEventCursor.DefaultMaximumEventsPerBatch;

    /// <inheritdoc/>
    /// <remarks>
    /// A collapsing projection writes to documents shared by several partitions that the read model watermark cannot
    /// guard, so a redelivered slice may be applied twice. Checkpointing after every slice keeps that window to the
    /// slice in flight. Partitioned subscribers keep the configured checkpoint interval.
    /// </remarks>
    protected override bool CheckpointAfterEveryBatch => _subscription.IsCollapsingProjection;

    bool DeliversPages { get; set; }

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _subscriberCallTelemetry = SubscriberCallTelemetry.Resolve(ServiceProvider);
        if (State.IsPrepared && State.ObserverKey != ObserverKey.NotSet)
        {
            _observer = GrainFactory.GetGrain<IObserver>(State.ObserverKey);
            _subscription = await _observer.GetSubscription();
            if (_subscriberCallTelemetry is not null && _subscription.IsSubscribed)
            {
                if (typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType))
                {
                    var observerType = await SubscriberCallTelemetry.ReadObserverType(storage, State.ObserverKey);
                    _subscriberCallMeasurement = new(_subscriberCallTelemetry, State.ObserverKey.EventStore, observerType);
                }
                else
                {
                    await ResolveSubscriberSubject(State.ObserverKey, restoreMeasurement: true);
                }
            }
        }
        await base.OnActivateAsync(cancellationToken);
        var jobs = ServiceProvider.GetService<IOptions<JobsOptions>>()?.Value;
        _durableCheckpoints = new(jobs?.StepCheckpointBatchInterval ?? 1);
        var interval = jobs?.StepCheckpointFlushInterval ?? TimeSpan.Zero;
        if (interval > TimeSpan.Zero)
        {
            this.RegisterGrainTimer(_ => FlushPendingCheckpoint(), new GrainTimerCreationOptions
            {
                DueTime = interval,
                Period = interval,
                Interleave = false
            });
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This is the activation-side entry point. The step's own background work never calls it through the grain
    /// reference; it reaches the activation through <see cref="ReportFromWork"/> instead.
    /// </remarks>
    public async Task<EventSequenceNumber> ReportNewSuccessfullyHandledEvent(EventSequenceNumber lastHandledEventSequenceNumber)
    {
        using var scope = logger.BeginJobStepScope(State);
        if (RecordHandled(lastHandledEventSequenceNumber))
        {
            await FlushCheckpoint();
        }

        return State.LastSuccessfullyHandledEventSequenceNumber;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This is the activation-side entry point, used by the flush timer. The step's own background work reaches the
    /// activation through <see cref="FlushFromWork"/> instead.
    /// </remarks>
    public async Task<EventSequenceNumber> FlushCheckpoint(bool start = false)
    {
        await _flushGate.WaitAsync();
        try
        {
            var capture = CaptureFlush(start);
            var windows = await ConfirmWindows(capture, error =>
            {
                _checkpointFailure = error;
                return Task.CompletedTask;
            });
            return await CommitFlush(capture, windows);
        }
        finally
        {
            _flushGate.Release();
        }
    }

    /// <inheritdoc/>
    protected override ValueTask InitializeState(HandleEventsForObserverArguments request)
    {
        if (State.ObserverKey != request.ObserverKey)
        {
            _subscriberSubjectResolved = false;
        }

        _subscriberCallMeasurement = new(_subscriberCallTelemetry, request.ObserverKey.EventStore, request.ObserverType)
        {
            Subject = _subscriberSubjectResolved ? _subscriberCallMeasurement.Subject : null
        };
        State.ObserverKey = request.ObserverKey;
        State.EventObservationState = request.EventObservationState;
        State.ReplayJobId = request.EventObservationState == EventObservationState.Replay ? State.Id.JobId : null;
        State.EventTypes = request.EventTypes.ToArray();
        State.ReaderScope = request.ReaderScope;
        State.StartEventSequenceNumber = request.StartEventSequenceNumber;
        State.EndEventSequenceNumber = request.EndEventSequenceNumber;
        State.SkipFailedPartitions = request.SkipFailedPartitions;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    protected override ValueTask<HandleEventsForPartitionResult?> CreateCancelledResultFromCurrentState(HandleEventsForObserverState currentState) =>
        ValueTask.FromResult<HandleEventsForPartitionResult?>(new(currentState.LastSuccessfullyHandledEventSequenceNumber));

    /// <inheritdoc/>
    protected override async Task<Monads.Result<PrepareJobStepError>> PrepareStep(HandleEventsForObserverArguments request)
    {
        try
        {
            logger.Preparing(request.StartEventSequenceNumber, request.EndEventSequenceNumber);
            _observer = GrainFactory.GetGrain<IObserver>(request.ObserverKey);
            _subscription = await _observer.GetSubscription();

            if (_subscription.IsSubscribed)
            {
                logger.SuccessfullyPrepared();
                return Result.Success<PrepareJobStepError>();
            }

            logger.PreparingStoppedUnsubscribed();
            return Result.Failed(PrepareJobStepError.CannotPrepare);
        }
        catch (Exception e)
        {
            logger.FailedPreparing(e, nameof(HandleEventsForObserver));
            return Result.Failed(PrepareJobStepError.UnexpectedErrorPreparing);
        }
    }

    /// <inheritdoc/>
    protected override Task<Catch<JobStepResult>> PerformStep(HandleEventsForObserverState currentState, CancellationToken cancellationToken)
    {
        // Legacy truncated state cannot be re-prepared here. Let the normal terminal path notify the owning job.
        if (currentState.ObserverKey == ObserverKey.NotSet)
        {
            logger.MissingObserverKey(currentState.Id.JobId, currentState.Id.JobStepId);
            return Task.FromResult<Catch<JobStepResult>>(JobStepResult.Failed("The prepared job step state was missing its observer key"));
        }

        return PerformPreparedStep(currentState, cancellationToken);
    }

    static AppendedEvent[] SetObservationStateIfSpecified(EventObservationState eventObservationState, BoundedEventCursor events)
    {
        if (eventObservationState != EventObservationState.None)
        {
            return events.Current.Select(@event =>
                @event with
                {
                    Context = @event.Context with
                    {
                        ObservationState = eventObservationState
                    }
                }).ToArray();
        }

        return events.Current.ToArray();
    }

    static AppendedEvent[] FilterRedactedEventsForUnsubscribedTypes(AppendedEvent[] events, HashSet<EventTypeId> nonRedactionEventTypeIds)
    {
        if (nonRedactionEventTypeIds.Count == 0)
        {
            return events;
        }

        var filtered = new AppendedEvent[events.Length];
        var count = 0;
        foreach (var @event in events)
        {
            if (@event.Context.EventType.Id != GlobalEventTypes.Redaction)
            {
                filtered[count++] = @event;
                continue;
            }

            if (@event.Content is not IDictionary<string, object?> contentDict || !contentDict.TryGetValue("originalEventType", out var originalEventTypeObj))
            {
                continue;
            }

            var originalEventTypeId = originalEventTypeObj?.ToString();
            if (originalEventTypeId is not null && nonRedactionEventTypeIds.Contains(new EventTypeId(originalEventTypeId)))
            {
                filtered[count++] = @event;
            }
        }

        return count == filtered.Length ? filtered : filtered[..count];
    }

    static IEnumerable<AppendedEvent[]> GetConsecutivePartitionBatches(AppendedEvent[] events)
    {
        var index = 0;
        while (index < events.Length)
        {
            var partition = events[index].Context.EventSourceId;
            var start = index;
            while (index < events.Length && events[index].Context.EventSourceId == partition)
            {
                index++;
            }

            yield return events[start..index];
        }
    }

    static HandleEventsForPartitionResult CreateResult(EventSequenceNumber lastSuccessfullyHandled) => new(lastSuccessfullyHandled);

    static ObserverSubscriberResult RequirePageProgress(ObserverSubscriberResult answer, int handled) =>
        // A successful reply must acknowledge a prefix of this slice, not an earlier or unsent position.
        answer.State == ObserverSubscriberState.Ok && handled == 0
            ? ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "The subscriber did not acknowledge an event in the page slice")
            : answer;

    static int AcknowledgedPrefixLength(AppendedEvent[] slice, EventSequenceNumber position) =>
        position.IsActualValue ? Array.FindIndex(slice, @event => @event.Context.SequenceNumber == position) + 1 : 0;

    async Task ResolveSubscriberSubject(ObserverKey key, bool restoreMeasurement = false)
    {
        if (_subscriberSubjectResolved) return;

        var subject = await SubscriberCallMeasurement.ReadSubject(_observer, key);
        if (restoreMeasurement)
        {
            _subscriberCallMeasurement = new(_subscriberCallTelemetry, key.EventStore, subject?.ObserverType ?? ObserverType.Unknown);
        }

        _subscriberCallMeasurement = _subscriberCallMeasurement with { Subject = subject };
        _subscriberSubjectResolved = true;
    }

    async Task<Catch<JobStepResult>> PerformPreparedStep(HandleEventsForObserverState currentState, CancellationToken cancellationToken)
    {
        var lastSuccessfullyHandledEventSequenceNumber = EventSequenceNumber.Unavailable;
        _origin = currentState.EventObservationState.ToObservationOrigin();

        // PerformStep runs outside the activation. Only grain calls may access persistent State.
        _lastDurableCheckpoint = currentState.LastSuccessfullyHandledEventSequenceNumber;
        _subscription = await _observer.GetSubscription();

        // A subscriber that takes pages gets them in catch-up as well as in replay. Delivered one partition run at a time,
        // an interleaved sequence is one event per run, and every run then pays its own subscriber call, sink write and
        // durable checkpoint flush. The reports are coalesced per page the same way a replay does it.
        var isReplay = currentState.EventObservationState == EventObservationState.Replay;
        DeliversPages = isReplay || _subscription.SubscriberType.IsAssignableTo(typeof(IObserverPageSubscriber));
        _replayReports = DeliversPages ? new() : null;
        try
        {
            lastSuccessfullyHandledEventSequenceNumber = currentState.LastSuccessfullyHandledEventSequenceNumber;
            if (!_subscription.IsSubscribed)
            {
                logger.PerformingStoppedUnsubscribed();
                return JobStepResult.Failed(SubscriberDisconnected, "This should have been ensured in the Prepare operation");
            }
            if (cancellationToken.IsCancellationRequested)
            {
                logger.CancelledBeforeHandlingAnyEvents();
                return JobStepResult.Failed(PerformJobStepError.CancelledWithNoResult());
            }
            if (!typeof(IWebhookObserverSubscriber).IsAssignableFrom(_subscription.SubscriberType)) await ResolveSubscriberSubject(currentState.ObserverKey);
            var eventSequenceStorage = GetEventSequenceStorage(
                currentState.ObserverKey.EventStore,
                currentState.ObserverKey.Namespace,
                currentState.ObserverKey.EventSequenceId);
            var scopedEventTypes = ObserverReaderScope
                .ForRequest(currentState.ReaderScope, currentState.EventTypes)
                .EventTypesToRead(currentState.EventTypes);
            var eventTypesToRead = scopedEventTypes?.ToArray()
                ?? await ResolveFallbackEventTypesToRead(_subscription.EventTypes);
            _generationPins = eventTypesToRead.ToArray();
            _generationEventStore = currentState.ObserverKey.EventStore;
            var nonRedactionEventTypeIds = eventTypesToRead
                .Where(et => et.Id != GlobalEventTypes.Redaction)
                .Select(et => et.Id)
                .ToHashSet();
            _eventTypes = storage.GetEventStore(currentState.ObserverKey.EventStore).EventTypes;
            _eventTypeSchemas = (await _eventTypes.GetFor(eventTypesToRead))
                .ToDictionary(_ => _.Type);

            // Baseline every window before dispatch: losing a silo before the first checkpoint must be detectable.
            if (!Advanced(await FlushFromWork(start: true)))
            {
                return ClosedResult();
            }

            // A storage batch can hold thousands of events; a client or webhook subscriber gets them a bounded call
            // at a time, so its timeout guards a known amount of work and every answered call is checkpointed.
            var maxEventsPerCall = await configurationProvider.GetMaxEventsPerSubscriberCallForObserver(currentState.ObserverKey, _subscription.SubscriberType);
            _legacyCallBounds = await configurationProvider.GetLegacyCallBoundsForObserver(currentState.ObserverKey, _subscription);
            var storageEvents = Storage.EventSequences.BoundedEventCursor.Over(
                await eventSequenceStorage.GetRange(
                    GetReadStartAndLogRange(currentState),
                    currentState.EndEventSequenceNumber,
                    eventTypes: eventTypesToRead,
                    cancellationToken: cancellationToken),
                maxEventsPerCall);

            // Replay pages are sized by the read model batch size and keep the storage batches whole. Every other
            // delivery is sliced, so one subscriber call never carries a whole storage batch.
            var maximumEventsPerCall = _subscription.SubscriberType.IsAssignableTo(typeof(IUnpartitionedObserverSubscriber))
                ? Math.Min(MaxEventsPerBatch, ObserverSubscriberExtensions.MaximumEventsPerUnpartitionedCall)
                : MaxEventsPerBatch;
            var deliversPages = DeliversPages && _subscription.SubscriberType.IsAssignableTo(typeof(IObserverPageSubscriber));

            // A replay rebuilds from scratch, so its pages are as large as the read model batch. A catch-up applies to a live
            // read model, where a redelivered slice may be applied twice: its pages keep the slice bound of the per-partition path.
            var replaying = currentState.EventObservationState == EventObservationState.Replay;
            using var events = new BoundedEventCursor(storageEvents, deliversPages && replaying ? int.MaxValue : maximumEventsPerCall);

            // Keep saved exclusions across restarts and refresh current exclusions on each attempt so the observer
            // records newly excluded partitions for settlement.
            var failedPartitions = currentState.SkipFailedPartitions ? await ReadCatchUpExclusions(currentState) : [];

            var subscriberTimeout = await configurationProvider.GetSubscriberTimeoutForObserver(currentState.ObserverKey);
            var maximumPageSize = _options.Value.ReadModels.MaxBatchSize;
            _pageLimit = maximumPageSize;
            await DrainAbandonedDeliveriesBeforeHandling(currentState.ObserverKey, cancellationToken);

            var lastEventSequenceNumberAttempted = EventSequenceNumber.Unavailable;
            var lastScannedEventSequenceNumber = EventSequenceNumber.Unavailable;
            while (await events.MoveNext())
            {
                var eventsRead = SetObservationStateIfSpecified(currentState.EventObservationState, events)
                    .OrderBy(_ => _.Context.SequenceNumber)
                    .ToArray();
                LogCatchUpReadBatch(currentState, eventsRead);
                var eventsToHandle = FilterRedactedEventsForUnsubscribedTypes(eventsRead, nonRedactionEventTypeIds);
                eventsToHandle = _subscription.Filters.Apply(eventsToHandle);

                var usePages = DeliversPages &&
                    _subscription.SubscriberType.IsAssignableTo(typeof(IObserverPageSubscriber));
                var usePartitionPages = _subscription.DeliversPartitionPages;
                if ((usePages || usePartitionPages) && failedPartitions.Count > 0)
                {
                    eventsToHandle = eventsToHandle.Where(_ => !failedPartitions.Contains(_.Context.EventSourceId)).ToArray();
                }

                foreach (var page in usePages ? eventsToHandle.Chunk(maximumPageSize) : Enumerable.Repeat(eventsToHandle, 1))
                {
                    var unit = page;

                    if (usePartitionPages)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            if (!await FlushReplayReports()) return ClosedResult();
                            LogCancelled(lastSuccessfullyHandledEventSequenceNumber);
                            return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
                        }

                        var (pageStepResult, pageLastSuccessful) = await HandlePartitionPage(currentState, unit, subscriberTimeout, failedPartitions, lastSuccessfullyHandledEventSequenceNumber, cancellationToken);
                        lastSuccessfullyHandledEventSequenceNumber = pageLastSuccessful;
                        if (pageStepResult is not null) return pageStepResult;
                        if (!await FlushReplayReports()) return ClosedResult();
                        continue;
                    }

                    if (usePages)
                    {
                        var (result, settled, lastSuccessful) = await HandlePage(
                            currentState, page, lastSuccessfullyHandledEventSequenceNumber, (subscriberTimeout, cancellationToken));
                        lastSuccessfullyHandledEventSequenceNumber = lastSuccessful;
                        if (result is not null) return result;
                        if (settled == page.Length) continue;

                        // Only preparation failures can fall back, and only the still unhandled suffix can be sent again.
                        unit = page[settled..];
                    }

                    // Dispatch consecutive same-partition batches sequentially, in global sequence order, and return
                    // immediately on the first failure instead of continuing to later partitions. This is intentional:
                    // a projection that resolves keys, joins, or child collections across event sources depends on
                    // earlier partitions already being materialized in the sink, so processing past a failed partition
                    // would layer state onto a parent that never materialized and silently produce an inconsistent read
                    // model. Halting preserves the same global-order contract live observation relies on and surfaces
                    // the failure through PartitionFailed so it can be recovered before more state is built on top of it.
                    foreach (var partitionEvents in GetConsecutivePartitionBatches(unit))
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            if (!await FlushReplayReports()) return ClosedResult();
                            LogCancelled(lastSuccessfullyHandledEventSequenceNumber);
                            return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
                        }

                        var partition = partitionEvents[0].Context.EventSourceId;
                        if (failedPartitions.Contains(partition))
                        {
                            logger.SkippingFailedPartition(partition);
                            continue;
                        }

                        var slices = await SlicesOf(partitionEvents);
                        for (var sliceIndex = 0; sliceIndex < slices.Count; sliceIndex++)
                        {
                            // Asking for the address can take a while, so whether to stop is checked after it, also for the first slice.
                            await FollowCollapsingProjection(cancellationToken);
                            if (cancellationToken.IsCancellationRequested)
                            {
                                if (!await FlushReplayReports()) return ClosedResult();
                                LogCancelled(lastSuccessfullyHandledEventSequenceNumber);
                                return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
                            }

                            var slice = slices[sliceIndex];
                            var handleEventsResult = await HandlePartitionEvents(partition, slice.Events, slice.Prepared, subscriberTimeout, cancellationToken);
                            if (handleEventsResult.TryGetException(out var handleEventsException))
                            {
                                var exceptionMessages = handleEventsException.GetAllMessages().ToArray();
                                var exceptionStackTrace = handleEventsException.StackTrace ?? string.Empty;
                                lastEventSequenceNumberAttempted = slice.Events[0].Context.SequenceNumber;
                                if (TransientTimeouts.IsTimeout(handleEventsException))
                                {
                                    // The observer is not told yet: it is the grain that was too busy to answer, and the job runs
                                    // the step again before it reports the partition.
                                    var shortMessage = TransientTimeouts.ShortMessageFor(handleEventsException);
                                    logger.StepTimedOut(shortMessage);
                                    var messages = SubscriberTimeoutIdentity.IncludeIn(handleEventsException, [shortMessage]);
                                    if (!await FlushReplayReports()) return ClosedResult();
                                    if (!Advanced(await FlushFromWork()))
                                    {
                                        return ClosedResult();
                                    }

                                    return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                                        CreateResult(_lastDurableCheckpoint) with
                                        {
                                            TransientFailure = new(partition, lastEventSequenceNumberAttempted, messages) { DeliveryFence = _deliveryFence }
                                        },
                                        messages,
                                        string.Empty));
                                }

                                logger.FailedPerforming(handleEventsException, nameof(HandleEventsForObserver));
                                if (!await FlushReplayReports()) return ClosedResult();
                                if (!Advanced(await ConfirmFromWork())) return ClosedResult();
                                await ReportPartitionFailure(currentState, partition, lastEventSequenceNumberAttempted, exceptionMessages, exceptionStackTrace, handleEventsException.ToFailureKind());
                                if (!Advanced(await FlushFromWork()))
                                {
                                    return ClosedResult();
                                }

                                return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                                    CreateResult(_lastDurableCheckpoint),
                                    TransientTimeouts.ShortenForStep(exceptionMessages),
                                    string.Empty));
                            }
                            if (handleEventsResult.TryGetResult(out var handledEventsResult))
                            {
                                var (eventObserverResult, handledEvents) = handledEventsResult;
                                var (result, newLastSuccessfullyHandledEventSequenceNumber) = await HandleSubscriberResult(
                                    currentState,
                                    partition,
                                    eventObserverResult,
                                    handledEvents,
                                    lastSuccessfullyHandledEventSequenceNumber,
                                    cancellationToken,
                                    delivery: (false, sliceIndex + 1 < slices.Count ? failedPartitions : null));
                                lastSuccessfullyHandledEventSequenceNumber = newLastSuccessfullyHandledEventSequenceNumber;
                                if (result is not null)
                                {
                                    return result;
                                }

                                // A slice that was not handled stops the partition: later slices must not overtake it.
                                if (eventObserverResult.State != ObserverSubscriberState.Ok)
                                {
                                    break;
                                }
                            }
                        }
                    }
                }

                if (!await FlushReplayReports()) return ClosedResult();

                if (eventsRead.Length != 0)
                {
                    lastScannedEventSequenceNumber = eventsRead[^1].Context.SequenceNumber;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (lastSuccessfullyHandledEventSequenceNumber == EventSequenceNumber.Unavailable)
            {
                using (logger.BeginObserverKeyScope(currentState.ObserverKey))
                {
                    logger.HandledNoEvents();
                }
            }
            else
            {
                logger.HandledAllEvents(lastSuccessfullyHandledEventSequenceNumber);
            }

            if (!Advanced(await FlushFromWork()))
            {
                return ClosedResult();
            }

            if (_partitionFailedInSweep)
            {
                // The partitions that failed are parked for the retry job; the step does not claim to have covered them.
                return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                    CreateResult(_lastDurableCheckpoint),
                    ["One or more partitions failed and are parked for recovery"],
                    string.Empty));
            }

            return JobStepResult.Succeeded(CreateResult(_lastDurableCheckpoint) with
            {
                LastScannedEventSequenceNumber = lastScannedEventSequenceNumber
            });
        }
        catch (TaskCanceledException)
        {
            if (!await FlushReplayReportsAfterFailure()) return ClosedResult();
            LogCancelled(lastSuccessfullyHandledEventSequenceNumber);
            return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (!await FlushReplayReportsAfterFailure()) return ClosedResult();
            LogCancelled(lastSuccessfullyHandledEventSequenceNumber);
            return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
        }
        catch (Exception e) when (TransientTimeouts.IsTimeout(e))
        {
            if (!await FlushReplayReportsAfterFailure()) return ClosedResult();
            var message = TransientTimeouts.ShortMessageFor(e);
            logger.StepTimedOut(message);
            return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                CreateResult(_lastDurableCheckpoint),
                SubscriberTimeoutIdentity.IncludeIn(e, [message]),
                string.Empty));
        }
        catch (Exception e)
        {
            if (!await FlushReplayReportsAfterFailure()) return ClosedResult();
            logger.FailedPerforming(e, nameof(HandleEventsForObserver));
            if (!lastSuccessfullyHandledEventSequenceNumber.IsActualValue)
            {
                return e;
            }

            logger.FailedWithPartialSuccess(e, lastSuccessfullyHandledEventSequenceNumber);
            return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(CreateResult(_lastDurableCheckpoint), e));
        }
    }

    /// <summary>
    /// Records the handled position. Must run on the activation.
    /// </summary>
    /// <param name="lastHandled">The last handled event sequence number.</param>
    /// <returns>True when the batch interval is reached and the checkpoint must be flushed.</returns>
    /// <exception cref="ObserverFlushFailed">A previous flush failed and the failure is still retained.</exception>
    bool RecordHandled(EventSequenceNumber lastHandled)
    {
        // The partitions of a page settle one after the other, and one that settles later can have handled less. Everything
        // up to the highest position is already handled or recorded as failed, so progress never moves back.
        if (!_subscription.DeliversPartitionPages || !_lastHandled.IsActualValue || lastHandled > _lastHandled)
        {
            _lastHandled = lastHandled;
        }

        if (_durableCheckpoints.Report(CheckpointAfterEveryBatch))
        {
            return true;
        }

        if (_checkpointFailure is not null)
        {
            throw new ObserverFlushFailed();
        }

        return false;
    }

    /// <summary>
    /// Captures what a flush needs from the activation. Must run on the activation.
    /// </summary>
    /// <param name="start">Whether to establish the window baseline before handling a new range.</param>
    /// <returns>The <see cref="FlushCapture"/>.</returns>
    /// <exception cref="ObserverFlushFailed">A previous flush failed and the failure is still retained.</exception>
    FlushCapture CaptureFlush(bool start)
    {
        if (start)
        {
            _bulkWindowPin = null;
            _bulkWindowPinnedAt = null;
            _checkpointFailure = null;
            _lastHandled = State.LastSuccessfullyHandledEventSequenceNumber;
            _durableCheckpoints.Persisted();
        }

        if (_checkpointFailure is not null)
        {
            throw new ObserverFlushFailed();
        }

        // Capture the handled position before awaiting: later deliveries cannot be covered by this flush.
        return new(
            _lastHandled,
            new(_subscription.ObserverKey, ObserverType.Projection),
            State.EventObservationState == EventObservationState.Replay,
            start);
    }

    /// <summary>
    /// Confirms the buffered writes on every silo. Touches no activation state, so it can run outside the activation.
    /// </summary>
    /// <param name="capture">The <see cref="FlushCapture"/>.</param>
    /// <param name="onFailure">Retains a failure of the confirmation; awaited before the failure is rethrown.</param>
    /// <returns>The windows confirmed per silo.</returns>
    async Task<IReadOnlyDictionary<SiloAddress, Guid[]>> ConfirmWindows(FlushCapture capture, Func<Exception, Task> onFailure)
    {
        try
        {
            return await observerServiceClient.FlushAllFor(capture.Observer, capture.IsReplay);
        }
        catch (Exception error)
        {
            await onFailure(error);
            throw;
        }
    }

    BulkWindowLost LostWindow(FlushCapture capture, IReadOnlyDictionary<SiloAddress, Guid[]> windows) =>
        new(BulkWindowLostReason.Describe(
            capture.Observer,
            capture.IsReplay,
            capture.Handled,
            State.LastSuccessfullyHandledEventSequenceNumber,
            _bulkWindowPin,
            _bulkWindowPinnedAt is { } pinnedAt ? _clock.GetUtcNow() - pinnedAt : null,
            windows));

    /// <summary>
    /// Advances the durable checkpoint once the windows are confirmed. Must run on the activation.
    /// </summary>
    /// <param name="capture">The <see cref="FlushCapture"/> the windows were confirmed for.</param>
    /// <param name="windows">The windows confirmed per silo.</param>
    /// <returns>The last confirmed durable event sequence number.</returns>
    /// <exception cref="BulkWindowLost">The windows no longer match the range-start pin on a silo.</exception>
    async Task<EventSequenceNumber> CommitFlush(FlushCapture capture, IReadOnlyDictionary<SiloAddress, Guid[]> windows)
    {
        try
        {
            if (capture.Start)
            {
                // Only the range-start flush sets the pin, including silos with no open window.
                _bulkWindowPin = windows.ToDictionary(_ => _.Key, _ => _.Value.ToArray());
                _bulkWindowPinnedAt = _clock.GetUtcNow();
            }
            else
            {
                EnsurePinnedWindows(capture, windows);
            }
            var handled = capture.Handled;
            var previousCheckpoint = State.LastSuccessfullyHandledEventSequenceNumber;
            if (handled.IsActualValue && handled != previousCheckpoint)
            {
                // Base timer, status and cancellation writes now see only confirmed durable progress.
                State.LastSuccessfullyHandledEventSequenceNumber = handled;
                var writeStateResult = await WriteStateAsync();
                if (writeStateResult.TryGetException(out var error))
                {
                    logger.FailedToPersistSuccessfullyHandledEvent(error, handled);
                    writeStateResult.RethrowError();
                }

                LogCatchUpCheckpoint(State, previousCheckpoint, handled);
            }

            // Progress reported while the flush was in flight is not covered by it and stays pending.
            if (handled == _lastHandled)
            {
                _durableCheckpoints.Persisted();
            }

            return State.LastSuccessfullyHandledEventSequenceNumber;
        }
        catch (Exception error)
        {
            _checkpointFailure = error;
            throw;
        }
    }

    void EnsurePinnedWindows(FlushCapture capture, IReadOnlyDictionary<SiloAddress, Guid[]> windows)
    {
        if (!MatchesBulkWindowPin(windows))
        {
            var error = LostWindow(capture, windows);
            _checkpointFailure = error;
            throw error;
        }
    }

    /// <summary>
    /// Reports progress from the step's background work. Every touch of the activation goes through
    /// TryInvokeOnActivation.
    /// </summary>
    /// <param name="lastHandled">The last handled event sequence number.</param>
    /// <returns>The last confirmed durable event sequence number, or why the step refused a callback.</returns>
    async Task<Result<EventSequenceNumber, ActivationCallbackRejected>> ReportFromWork(EventSequenceNumber lastHandled)
    {
        var recorded = await TryInvokeOnActivation(() =>
        {
            using var scope = logger.BeginJobStepScope(State);
            return Task.FromResult(RecordHandled(lastHandled));
        });
        if (recorded.TryGetError(out var rejection))
        {
            return rejection;
        }

        if (recorded.TryGetResult(out var mustFlush) && mustFlush)
        {
            return await FlushFromWork();
        }

        return await TryInvokeOnActivation(() => Task.FromResult(State.LastSuccessfullyHandledEventSequenceNumber));
    }

    /// <summary>
    /// Flushes the checkpoint from the step's background work: capture on the activation, confirm the windows
    /// outside it, then commit on the activation. The remote call never runs under the step's gate, and the commit
    /// is refused, and so records nothing, when the run was stopped in between.
    /// </summary>
    /// <param name="start">Whether to establish the window baseline before handling a new range.</param>
    /// <param name="commit">Whether to save the confirmed checkpoint, rather than only check the windows.</param>
    /// <returns>The durable event sequence number, or why the step refused a callback.</returns>
    async Task<Result<EventSequenceNumber, ActivationCallbackRejected>> FlushFromWork(bool start = false, bool commit = true)
    {
        await _flushGate.WaitAsync();
        try
        {
            var captured = await TryInvokeOnActivation(() =>
            {
                using var scope = logger.BeginJobStepScope(State);
                return Task.FromResult(CaptureFlush(start));
            });
            if (captured.TryGetError(out var rejection))
            {
                return rejection;
            }

            captured.TryGetResult(out var capture);
            var windows = await ConfirmWindows(
                capture,
                error => TryInvokeOnActivation(() =>
                {
                    _checkpointFailure = error;
                    return Task.CompletedTask;
                }));

            return await TryInvokeOnActivation(async () =>
            {
                using var scope = logger.BeginJobStepScope(State);
                if (commit) return await CommitFlush(capture, windows);

                EnsurePinnedWindows(capture, windows);
                return State.LastSuccessfullyHandledEventSequenceNumber;
            });
        }
        finally
        {
            _flushGate.Release();
        }
    }

    Task<Result<EventSequenceNumber, ActivationCallbackRejected>> ConfirmFromWork() => FlushFromWork(commit: false);

    bool Advanced(Result<EventSequenceNumber, ActivationCallbackRejected> outcome)
    {
        if (outcome.TryGetResult(out var durable))
        {
            _lastDurableCheckpoint = durable;
            return true;
        }

        if (outcome.TryGetError(out var rejection))
        {
            logger.CheckpointCallbackRejected(rejection, _lastDurableCheckpoint);
        }

        return false;
    }

    JobStepResult ClosedResult()
    {
        _stepClosed = true;
        return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
    }

    async Task FlushPendingCheckpoint()
    {
        if (!_durableCheckpoints.HasPendingCheckpoint || _checkpointFailure is not null)
        {
            return;
        }

        // A flush is already in flight and covers this progress, or the next tick will.
        if (!await _flushGate.WaitAsync(0))
        {
            return;
        }

        try
        {
            var capture = CaptureFlush(start: false);
            var windows = await ConfirmWindows(capture, error =>
            {
                _checkpointFailure = error;
                return Task.CompletedTask;
            });
            await CommitFlush(capture, windows);
        }
        catch (Exception error)
        {
            // A timer cannot fail PerformStep directly. Retain the failure and reject the next report/final flush.
            logger.FailedToPersistSuccessfullyHandledEvent(error, _lastHandled);
        }
        finally
        {
            _flushGate.Release();
        }
    }

    async Task<(JobStepResult? Result, int Settled, EventSequenceNumber LastSuccessful)> HandlePage(
        HandleEventsForObserverState currentState,
        AppendedEvent[] page,
        EventSequenceNumber lastSuccessful,
        (TimeSpan Timeout, CancellationToken Cancellation) delivery)
    {
        var offset = 0;
        while (offset < page.Length)
        {
            await FollowCollapsingProjection(delivery.Cancellation);
            if (delivery.Cancellation.IsCancellationRequested)
            {
                return (await CancelPage(lastSuccessful), offset, lastSuccessful);
            }

            var slice = page[offset..(offset + Math.Min(_pageLimit, page.Length - offset))];
            var dispatched = false;
            var reply = await TryHandleEvents(ObserverSubscriberKey.AllPartitions, slice, delivery.Timeout, page: true, onPageDispatch: () => dispatched = true);
            if (dispatched && reply.TryGetException(out var exception))
            {
                return (await HandlePageDispatchException(slice[0], exception), offset, lastSuccessful);
            }

            if (!reply.TryGetResult(out var handled))
            {
                return (null, offset, lastSuccessful);
            }

            var (answer, releasedEvents) = handled;
            var handledCount = AcknowledgedPrefixLength(slice, answer.LastSuccessfulObservation);
            answer = RequirePageProgress(answer, handledCount);

            var (result, last) = await HandleSubscriberResult(
                currentState, slice[0].Context.EventSourceId, answer, releasedEvents, lastSuccessful, delivery.Cancellation, delivery: (true, null));
            lastSuccessful = last;
            if (result is not null) return (result, offset, lastSuccessful);
            if (!await FlushReplayReports()) return (ClosedResult(), offset, lastSuccessful);

            offset += handledCount;
            ResizePageLimit(handledCount, slice.Length);
        }

        RecordSuccessfulObservation(currentState.ObserverKey);
        return (null, offset, lastSuccessful);
    }

    async Task<JobStepResult> CancelPage(EventSequenceNumber lastSuccessful)
    {
        if (!await FlushReplayReports()) return ClosedResult();
        LogCancelled(lastSuccessful);
        return JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(CreateResult(_lastDurableCheckpoint)));
    }

    void ResizePageLimit(int handled, int sent) => _pageLimit = handled < sent
        ? Math.Max(1, handled)
        : (int)Math.Min(_options.Value.ReadModels.MaxBatchSize, 2L * _pageLimit);

    async Task<(JobStepResult? Result, EventSequenceNumber LastSuccessfullyHandledEventSequenceNumber)> HandleSubscriberResult(
        HandleEventsForObserverState currentState,
        Key partition,
        ObserverSubscriberResult eventObserverResult,
        AppendedEvent[] handledEvents,
        EventSequenceNumber lastSuccessfullyHandledEventSequenceNumber,
        CancellationToken cancellationToken,
        (bool Page, HashSet<Key>? PartitionsToSkip) delivery = default)
    {
        var page = delivery.Page;

        switch (eventObserverResult.State)
        {
            case ObserverSubscriberState.Ok:
                LogCatchUpPartitionResult(currentState, handledEvents, eventObserverResult);

                // A page can take several calls, so HandlePage counts it once when all of it is handled.
                if (!page) RecordSuccessfulObservation(currentState.ObserverKey);

                // An accepted batch can hold nothing the subscriber handled. The progress already made still stands, including what
                // is not durable yet, and there is nothing to count.
                if (!eventObserverResult.LastSuccessfulObservation.IsActualValue)
                {
                    return (null, lastSuccessfullyHandledEventSequenceNumber);
                }

                if (!await RecordAndReportSubscriberEvents(partition, handledEvents, eventObserverResult.LastSuccessfulObservation, page, cancellationToken))
                {
                    // This batch is neither checkpointed nor counted here. The next run resumes from the last durable
                    // checkpoint, so it handles every batch since then again; the observer recognizes the reports it
                    // already took while it still remembers this step.
                    return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
                }

                return (null, eventObserverResult.LastSuccessfulObservation);
            case ObserverSubscriberState.Failed:
            case var _ when page:
                return await HandleFailedSubscriberResult(
                    currentState,
                    partition,
                    eventObserverResult,
                    handledEvents,
                    lastSuccessfullyHandledEventSequenceNumber,
                    cancellationToken,
                    page);
            case ObserverSubscriberState.Disconnected:
                LogCatchUpPartitionResult(currentState, handledEvents, eventObserverResult);
                var lastEventSequenceNumberAttempted = handledEvents[0].Context.SequenceNumber;
                logger.EventHandlerDisconnected(partition, lastSuccessfullyHandledEventSequenceNumber);
                if (!await FlushReplayReports()) return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
                if (!Advanced(await ConfirmFromWork())) return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
                await ReportPartitionFailure(currentState, partition, lastEventSequenceNumberAttempted, [SubscriberDisconnected], string.Empty, FailureKind.Disconnected);
                if (!Advanced(await FlushFromWork()))
                {
                    return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
                }

                return (
                    JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                        CreateResult(_lastDurableCheckpoint),
                        [SubscriberDisconnected],
                        string.Empty)),
                    lastSuccessfullyHandledEventSequenceNumber);
            default:
                LogCatchUpPartitionResult(currentState, handledEvents, eventObserverResult);
                return delivery.PartitionsToSkip is { } partitionsToSkip
                    ? await HandleUnsentSlices(partition, (eventObserverResult, handledEvents), lastSuccessfullyHandledEventSequenceNumber, partitionsToSkip, cancellationToken)
                    : (null, lastSuccessfullyHandledEventSequenceNumber);
        }
    }

    async Task<(JobStepResult? Result, EventSequenceNumber LastHandled)> HandleUnsentSlices(
        Key partition,
        (ObserverSubscriberResult Answer, AppendedEvent[] Events) reply,
        EventSequenceNumber lastHandled,
        HashSet<Key> partitionsToSkip,
        CancellationToken cancellationToken)
    {
        var (answer, events) = reply;

        // Without a deferral's resume point, stop at the last durable checkpoint rather than claiming unsent events.
        if (answer.State != ObserverSubscriberState.Deferred || answer.Deferral is not { } deferral)
        {
            if (await FlushReplayReports()) Advanced(await FlushFromWork());
            return (ClosedResult(), lastHandled);
        }

        if (answer.HandledAnyEvents)
        {
            if (!await RecordAndReportSubscriberEvents(partition, events, answer.LastSuccessfulObservation, false, cancellationToken))
            {
                return (ClosedResult(), lastHandled);
            }

            lastHandled = answer.LastSuccessfulObservation;
        }

        if (!Advanced(await ConfirmFromWork())) return (ClosedResult(), lastHandled);
        await _observer.PartitionDeferred(partition, deferral);
        partitionsToSkip.Add(partition);
        return (null, lastHandled);
    }

    async Task<bool> RecordAndReportHandledEvents(Key partition, AppendedEvent[] handledEvents, EventSequenceNumber handledUpTo, CancellationToken cancellationToken)
    {
        var counts = handledEvents
            .Where(e => e.Context.SequenceNumber <= handledUpTo)
            .CountByEventType();
        var report = new HandledEventsReport(partition, counts, JobStepId, handledUpTo);
        if (_replayReports is not null)
        {
            _replayReports.Add(report);
            return true;
        }

        if (!Advanced(await ReportFromWork(handledUpTo))) return false;
        await TransientTimeouts.ReportHandledEventsWithoutFailing(_observer, report, TransientRetryDelay, logger, cancellationToken);
        return true;
    }

    async Task<bool> FlushReplayReportsAfterFailure()
    {
        try
        {
            return await FlushReplayReports();
        }
        catch (Exception exception)
        {
            logger.FailedPerforming(exception, nameof(HandleEventsForObserver));
            return true;
        }
    }

    async Task<bool> FlushReplayReports()
    {
        if (_replayReports?.LastHandled.IsActualValue != true) return true;
        var lastHandled = _replayReports.LastHandled;
        var reports = _replayReports.Reports;
        _replayReports.Clear();
        if (!Advanced(await ReportFromWork(lastHandled))) return false;

        // Events already handled before a stop still need their counts reported; cancellation only stops dispatch.
        await TransientTimeouts.ReportHandledEventsBatchWithoutFailing(
            _observer, JobStepId, reports, TransientRetryDelay, logger, CancellationToken.None);
        return true;
    }

    async Task<(JobStepResult Result, EventSequenceNumber LastSuccessfullyHandledEventSequenceNumber)> HandleFailedSubscriberResult(
        HandleEventsForObserverState currentState,
        Key partition,
        ObserverSubscriberResult eventObserverResult,
        AppendedEvent[] handledEvents,
        EventSequenceNumber lastSuccessfullyHandledEventSequenceNumber,
        CancellationToken cancellationToken,
        bool page = false)
    {
        LogCatchUpPartitionResult(currentState, handledEvents, eventObserverResult);
        var claimedHandledEvents = eventObserverResult.HandledAnyEvents;
        eventObserverResult = eventObserverResult with { LastSuccessfulObservation = FailedDelivery.LastHandled(eventObserverResult.LastSuccessfulObservation, handledEvents) };
        var lastEventSequenceNumberAttempted = FailedDelivery.Position(eventObserverResult.LastSuccessfulObservation, handledEvents);
        var handledCount = EventCount.Zero;
        try
        {
            // Reporting handled progress can itself trigger the checkpoint flush before explicit confirmation.
            if (eventObserverResult.HandledAnyEvents)
            {
                handledCount = handledEvents.Count(_ => _.Context.SequenceNumber <= eventObserverResult.LastSuccessfulObservation);
                if (!await RecordAndReportSubscriberEvents(partition, handledEvents, eventObserverResult.LastSuccessfulObservation, page, cancellationToken))
                {
                    return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
                }

                lastSuccessfullyHandledEventSequenceNumber = eventObserverResult.LastSuccessfulObservation;
            }
            else if (claimedHandledEvents && !Advanced(await TryInvokeOnActivation(() => Task.FromResult(State.LastSuccessfullyHandledEventSequenceNumber))))
            {
                // Recording handled events tells whether the run was closed in the meantime. There is nothing to record here, so it is
                // asked for directly: a closed run must not report a failure.
                return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
            }

            if (eventObserverResult.FailedAt.IsActualValue && eventObserverResult.FailedPartition is not null)
            {
                partition = eventObserverResult.FailedPartition;
                lastEventSequenceNumberAttempted = eventObserverResult.FailedAt;
            }

            logger.FailedHandlingEvents(partition, handledCount, lastEventSequenceNumberAttempted, lastSuccessfullyHandledEventSequenceNumber);
            if (!await FlushReplayReports()) return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
            if (!Advanced(await ConfirmFromWork())) return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
        }
        catch (Exception error) when (error.GetType() == typeof(BulkWindowHasFailedWrites) || error.GetType() == typeof(ObserverFlushFailed))
        {
            var originalError = await RecordNamedFailureForMarkedWindow(currentState, eventObserverResult, error);
            if (!ReferenceEquals(originalError, error)) ExceptionDispatchInfo.Throw(originalError);

            throw;
        }

        var failedAt = lastEventSequenceNumberAttempted.IsActualValue ? lastEventSequenceNumberAttempted : currentState.StartEventSequenceNumber;
        await ReportPartitionFailure(
            currentState,
            partition,
            eventObserverResult.WebhookGone is not null && eventObserverResult.FailedAt.IsActualValue ? eventObserverResult.FailedAt : failedAt,
            eventObserverResult.ExceptionMessages,
            eventObserverResult.ExceptionStackTrace,
            FailureKind.Handling,
            eventObserverResult.FailurePolicy,
            eventObserverResult.WebhookGone);

        if (!Advanced(await FlushFromWork()))
        {
            return (ClosedResult(), lastSuccessfullyHandledEventSequenceNumber);
        }

        return (
            JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
                CreateResult(_lastDurableCheckpoint),
                eventObserverResult.ExceptionMessages,
                eventObserverResult.ExceptionStackTrace)),
            lastSuccessfullyHandledEventSequenceNumber);
    }

    async Task<Exception> RecordNamedFailureForMarkedWindow(
        HandleEventsForObserverState currentState,
        ObserverSubscriberResult result,
        Exception error)
    {
        if (result.FailedPartition is not { } failedPartition || !result.FailedAt.IsActualValue) return error;

        try
        {
            // A timer may have already seen the marked window. Read its retained failure with the saved position.
            var saved = await TryInvokeOnActivation(() => Task.FromResult((
                Position: State.LastSuccessfullyHandledEventSequenceNumber,
                Failure: error is ObserverFlushFailed ? _checkpointFailure : error)));
            if (!saved.TryGetResult(out var checkpoint)) return error;
            if (checkpoint.Failure is not BulkWindowHasFailedWrites markedWindow || markedWindow.GetType() != typeof(BulkWindowHasFailedWrites)) return error;

            error = markedWindow;

            // The reply identifies the partition but may name a later event than the failed write.
            // Retry only from the uncheckpointed part of this step's range.
            var retryFrom = checkpoint.Position.IsActualValue ? checkpoint.Position.Next() : EventSequenceNumber.First;
            var stepStart = currentState.StartEventSequenceNumber;
            if (stepStart.IsActualValue && stepStart > retryFrom)
            {
                retryFrom = stepStart;
            }

            await ReportPartitionFailure(
                currentState,
                failedPartition,
                retryFrom,
                result.ExceptionMessages,
                result.ExceptionStackTrace,
                FailureKind.Handling,
                result.FailurePolicy,
                result.WebhookGone);
        }
        catch (Exception recordingError)
        {
            logger.FailedPerforming(recordingError, nameof(ReportPartitionFailure));
        }

        return error;
    }

    Task ReportPartitionFailure(
        HandleEventsForObserverState currentState,
        Key partition,
        EventSequenceNumber failedAt,
        IEnumerable<string> messages,
        string stackTrace,
        FailureKind kind,
        WebhookDeliveryFailurePolicy policy = WebhookDeliveryFailurePolicy.Retry,
        WebhookGoneDelivery? gone = null) =>
        currentState.ReplayJobId is not null || gone is not null
            ? _observer.PartitionFailed(partition, failedAt, messages, stackTrace, kind, null, null, new PartitionFailureContext(policy)
            {
                WebhookGone = gone,
                ReplayJobId = currentState.ReplayJobId
            })
            : _observer.PartitionFailed(partition, failedAt, messages, stackTrace, kind, failurePolicy: policy);

    async Task<JobStepResult> HandlePageDispatchException(AppendedEvent firstEvent, Exception exception)
    {
        var messages = TransientTimeouts.IsTimeout(exception)
            ? SubscriberTimeoutIdentity.IncludeIn(exception, [TransientTimeouts.ShortMessageFor(exception)])
            : TransientTimeouts.ShortenForStep(exception.GetAllMessages().ToArray());
        if (TransientTimeouts.IsTimeout(exception)) logger.StepTimedOut(messages[0]);
        if (!await FlushReplayReports()) return ClosedResult();
        if (!Advanced(await FlushFromWork())) return ClosedResult();

        // A page has no authoritative progress after an exception. Resume from the durable checkpoint,
        // just as for an exhausted per-run timeout, without counting or immediately re-dispatching it.
        return JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(
            CreateResult(_lastDurableCheckpoint) with
            {
                TransientFailure = new(firstEvent.Context.EventSourceId, firstEvent.Context.SequenceNumber, messages)
            },
            messages,
            string.Empty));
    }

    /// <summary>
    /// Points the step at the activation that live delivery uses for a collapsing projection.
    /// </summary>
    /// <param name="cancellationToken">The token that tells the step to stop. The observer is not asked once that has happened.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The projection relies on a single activation, whose key holds the address of the subscription, and that address can change
    /// while the step is running. Only the address is taken: the step keeps the event types, filters and subscriber it started with.
    /// It also keeps the address it has when the observer has no subscription or does not answer, because not knowing about a newer
    /// address is no reason to stop, let alone to fail the partition.
    /// </remarks>
    async Task FollowCollapsingProjection(CancellationToken cancellationToken)
    {
        if (!_subscription.IsCollapsingProjection || cancellationToken.IsCancellationRequested) return;
        try
        {
            var subscription = await _observer.GetSubscription();
            if (subscription.IsSubscribed && subscription.IsCollapsingProjection)
            {
                _subscription = _subscription with { SiloAddress = subscription.SiloAddress };
            }
        }
        catch (Exception error)
        {
            logger.KeepingAddressOfCollapsingProjection(error);
        }
    }

    async Task DrainAbandonedDeliveriesBeforeHandling(ObserverKey observerKey, CancellationToken cancellationToken)
    {
        _abandonedDeliveryHold = _subscription.SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient))
            ? await configurationProvider.GetAbandonedDeliveryHoldForObserver(observerKey)
            : TimeSpan.Zero;
        if (_abandonedDeliveryHold <= TimeSpan.Zero) return;
        var drain = new AbandonedDeliveryDrain(grainFactory, _clock, logger);
        foreach (var fence in await _observer.GetDeliveryFences())
        {
            await drain.Until(fence, cancellationToken);
            await _observer.ReleaseDeliveryFence(fence.Partition, fence.ReleaseBy);
        }
    }

    async Task<IReadOnlyList<(AppendedEvent[] Events, bool Prepared)>> SlicesOf(AppendedEvent[] partitionEvents)
    {
        if (!_legacyCallBounds.IsBounded)
        {
            return [(partitionEvents, false)];
        }

        try
        {
            var decrypted = await DecryptEvents(partitionEvents);
            return [.. _legacyCallBounds.Split(decrypted).Select(slice => (slice.ToArray(), true))];
        }
        catch (Exception)
        {
            // Hand the batch over unsliced so the existing failure handling reports the preparation failure.
            return [(partitionEvents, false)];
        }
    }

    async Task<Catch<(ObserverSubscriberResult Result, AppendedEvent[] HandledEvents), OneOf.Types.None>> HandlePartitionEvents(Key partition, AppendedEvent[] events, bool prepared, TimeSpan subscriberTimeout, CancellationToken cancellationToken)
    {
        if (_subscription.SubscriberType.IsAssignableTo(typeof(IAmOwnedByClient)))
        {
            return await TryHandleEvents(partition, events, subscriberTimeout, prepared: prepared);
        }

        var retrying = false;
        return await TransientTimeouts.RetryOnceOnTimeout(
            async () =>
            {
                // A second attempt is a new call, and the address can have changed while the first one timed out.
                if (retrying)
                {
                    await FollowCollapsingProjection(cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                return await TryHandleEvents(partition, events, subscriberTimeout, prepared: prepared);
            },
            TransientRetryDelay,
            timeout =>
            {
                retrying = true;
                logger.RetryingAfterTimeout(partition, TransientTimeouts.ShortMessageFor(timeout));
            },
            cancellationToken);
    }

    ObserverSubscriberContext CreateSubscriberContext(object? metadata, TimeSpan timeout, bool page) =>
        new ObserverSubscriberContext(metadata)
        {
            Origin = _origin,
            HandlingBudget = page && timeout > TimeSpan.Zero ? timeout / 2 : null
        }.WithDeadlines(timeout, _abandonedDeliveryHold, _clock);

    async Task<Catch<(ObserverSubscriberResult Result, AppendedEvent[] HandledEvents), OneOf.Types.None>> TryHandleEvents(
        Key partition,
        AppendedEvent[] events,
        TimeSpan subscriberTimeout,
        bool page = false,
        Action? onPageDispatch = null,
        bool prepared = false)
    {
        try
        {
            var decryptedEvents = prepared ? events : await DecryptEvents(events);
            var target = subscriberSelector.Select(_subscription, partition);

            // PerformStep (and everything it calls, including this method) runs off the grain's activation
            // thread - see the <remarks> on JobStep.PerformStep. The ambient Grain.GrainFactory property
            // validates the Orleans activation context on the calling thread and throws "Activation access
            // violation" when accessed here, so an explicitly injected IGrainFactory (a plain thread-safe
            // service) is used instead of the ambient property.
            var subscriber = grainFactory.GetGrain(_subscription.SubscriberType, _subscription.GetSubscriberKeyFor(partition, target.SiloAddress)) as IObserverSubscriber;
            var subscriberContext = CreateSubscriberContext(target.ConnectedClient ?? _subscription.Arguments, subscriberTimeout, page);
            _deliveryFence = AbandonedDeliveryDrain.Capture(_subscription, partition, target, subscriberContext);
            if (page) onPageDispatch?.Invoke();
            var result = page
                ? await ((IObserverPageSubscriber)subscriber!).OnNextPageWithin(subscriberTimeout, decryptedEvents, subscriberContext, _subscriberCallMeasurement, CancellationToken.None)
                : await subscriber!.OnNextWithin(subscriberTimeout, partition, decryptedEvents, subscriberContext, _subscriberCallMeasurement, CancellationToken.None);
            return (result, decryptedEvents);
        }
        catch (Exception ex)
        {
            if (TransientTimeouts.IsTimeout(ex) && _deliveryFence?.ReleaseBy is { } releaseBy)
            {
                await new AbandonedDeliveryDrain(grainFactory, _clock, logger).Until(new(partition, releaseBy, _deliveryFence.Targets ?? []), CancellationToken.None);
            }
            logger.ErrorHandling(ex, partition);
            return ex;
        }
    }

    async Task<bool> RecordAndReportSubscriberEvents(
        Key partition,
        AppendedEvent[] events,
        EventSequenceNumber handledUpTo,
        bool page,
        CancellationToken cancellationToken)
    {
        if (!page)
        {
            return await RecordAndReportHandledEvents(partition, events, handledUpTo, cancellationToken);
        }

        foreach (var group in events.Where(_ => _.Context.SequenceNumber <= handledUpTo).GroupBy(_ => _.Context.EventSourceId))
        {
            var handled = group.ToArray();
            if (!await RecordAndReportHandledEvents(group.Key, handled, handled[^1].Context.SequenceNumber, cancellationToken)) return false;
        }

        return true;
    }

    void LogCancelled(EventSequenceNumber lastHandledSequenceNumber)
    {
        if (!lastHandledSequenceNumber.IsActualValue)
        {
            logger.CancelledBeforeHandlingAnyEvents();
        }
        else
        {
            logger.CancelledAfterHandlingEvents(lastHandledSequenceNumber);
        }
    }

    /// <summary>
    /// Reads the walk's saved exclusions and refreshes its current exclusions with the observer.
    /// </summary>
    /// <param name="state">The running step's state.</param>
    /// <returns>The union of the saved and current partitions to skip on this attempt.</returns>
    async Task<HashSet<Key>> ReadCatchUpExclusions(HandleEventsForObserverState state)
    {
        IList<IncompletePartition>? saved = null;
        try
        {
            var jobs = storage.GetEventStore(state.ObserverKey.EventStore).GetNamespace(state.ObserverKey.Namespace).Jobs;
            var read = await jobs.Read<JobStateWithLastHandledEvent>(state.Id.JobId);
            if (!read.TryGetError(out var error) || error != Cratis.Choreography.Storage.Jobs.JobError.NotFound)
            {
                read.RethrowError();
            }

            if (read.TryGetResult(out var job)) saved = job.IncompletePartitions;
        }
        catch (Exception exception) when (exception is not OperationCanceledException && ObservationOnlyFailures.CanBeContained(exception))
        {
            logger.CatchUpExclusionsCouldNotBeRead(state.ObserverKey, state.Id.JobId, exception);
        }

        return [.. (saved ?? []).Select(_ => _.Partition), .. await _observer.GetFailedPartitionKeys()];
    }

    IEventSequenceStorage GetEventSequenceStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId) =>
        _eventSequenceStorage ??= storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(eventSequenceId);

    async Task<AppendedEvent[]> DecryptEvents(IEnumerable<AppendedEvent> events)
    {
        var kind = _subscription.SubscriberType.GetSubscriptionKind();
        var external = kind.UsesClientReleaseValues();
        var strict = kind == ObserverSubscriptionKind.EventStoreSubscription;
        if (_subscription.GenerationDelivery == EventGenerationDelivery.Pinned)
        {
            var release = eventGenerationRelease ?? throw new EventGenerationDeliveryNotSupported();
            if (strict)
            {
                return await EventCompliance.ReleaseForForwarding(() => release.ReleaseStrict(_generationEventStore, _generationPins, _eventTypeSchemas, events));
            }

            return external
                ? await release.ReleaseForExternalObserver(_generationEventStore, _generationPins, _eventTypeSchemas, events)
                : await release.Release(_generationEventStore, _generationPins, _eventTypeSchemas, events);
        }

        // The schemas read up front are those of the generations the observer subscribes to, while the events carry the
        // generation they were stored at - the schema of that generation is what says what to decrypt.
        var eventsToDecrypt = events as AppendedEvent[] ?? events.ToArray();
        if (_eventTypes is not null)
        {
            await _eventTypes.EnsureSchemasFor(_eventTypeSchemas, eventsToDecrypt);
        }

        if (strict)
        {
            return await EventCompliance.ReleaseForForwarding(() => eventCompliance.ReleaseStrict(eventsToDecrypt, _eventTypeSchemas));
        }

        return external
            ? await eventCompliance.ReleaseForExternalObserver(eventsToDecrypt, _eventTypeSchemas)
            : await eventCompliance.Release(eventsToDecrypt, _eventTypeSchemas);
    }

    /// <summary>
    /// Resolve the event types to read when the observer's subscription itself carries none - an observer
    /// subscribed to all events has no fixed list, since new event types can be registered after it subscribed,
    /// so its full, current set is resolved from the observer rather than trusted from the subscription snapshot.
    /// </summary>
    /// <param name="subscriptionEventTypes">The event types recorded on the current subscription.</param>
    /// <returns>The event types to read.</returns>
    async Task<EventType[]> ResolveFallbackEventTypesToRead(IEnumerable<EventType> subscriptionEventTypes)
    {
        var eventTypes = subscriptionEventTypes.ToArray();
        return eventTypes.Length != 0 ? eventTypes : (await _observer.GetEventTypes()).ToArray();
    }

    /// <summary>
    /// Checks every silo against the range-start pin; a missing silo or pin means no window.
    /// </summary>
    /// <param name="windows">The windows confirmed per silo.</param>
    /// <returns>Whether every silo still has exactly its pinned windows.</returns>
    bool MatchesBulkWindowPin(IReadOnlyDictionary<SiloAddress, Guid[]> windows) =>
        (_bulkWindowPin?.Keys ?? []).Union(windows.Keys).All(silo =>
            (_bulkWindowPin?.GetValueOrDefault(silo) ?? []).ToHashSet().SetEquals(windows.GetValueOrDefault(silo) ?? []));

    sealed record FlushCapture(EventSequenceNumber Handled, ObserverDetails Observer, bool IsReplay, bool Start);
}
