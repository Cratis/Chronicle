// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Placement;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.Providers;

namespace Cratis.Chronicle.Observation.Reducers.Clients;

/// <summary>
/// Represents an implementation of <see cref="IReducerObserverSubscriber"/>.
/// </summary>
/// <remarks>
/// We want this grain to be local to its activation. When a client connects, the service instance that
/// receives the connection will activate this grain and we then want it to be local to that service instance
/// and not perform a network hop. The <see cref="ObserverSubscriberKey"/> contains the silo address
/// which ensures the grain is placed on the silo that owns the <see cref="IReducerMediator"/> subscription
/// for this client.
/// </remarks>
/// <param name="reducerPipelineFactory"><see cref="IReducerPipelineFactory"/> for creating pipelines.</param>
/// <param name="reducerMediator"><see cref="IReducerMediator"/> for notifying actual clients.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="timeProvider"><see cref="TimeProvider"/> for deciding when the cached pipeline is due for a refresh.</param>
/// <param name="options">The telemetry configuration.</param>
/// <param name="configurationProvider">The <see cref="IConfigurationForObserverProvider"/> holding the kernel's page maximums, read for every delivery.</param>
/// <param name="storage">The <see cref="Storage.IStorage"/>, for finding out whether production's reducer handled what a rehearsal saw.</param>
/// <param name="announcedReadModels">The <see cref="IAnnouncedReadModels"/> telling when the read model's definition changed; only the refresh interval does when omitted.</param>
[ConnectedObserverPlacement]
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.Reducers)]
public partial class ReducerObserverSubscriber(
    IReducerPipelineFactory reducerPipelineFactory,
    IReducerMediator reducerMediator,
    ILogger<ReducerObserverSubscriber> logger,
    TimeProvider? timeProvider = null,
    IOptions<ChronicleOptions>? options = null,
    IConfigurationForObserverProvider? configurationProvider = null,
    Storage.IStorage? storage = null,
    IAnnouncedReadModels? announcedReadModels = null) : Grain<ReducerDefinition>, IReducerObserverSubscriber, IReducerPageObserverSubscriber
{
    /// <summary>
    /// How long a built pipeline - and the sink it resolved the target read model's definition to - is
    /// trusted before the next <see cref="OnNext"/> rebuilds it from the read model's current definition.
    /// </summary>
    /// <remarks>
    /// This grain activates once per partition and keeps running for as long as the client stays connected -
    /// potentially the activation's entire lifetime, since nothing here ever deactivates it on its own. A
    /// read model's definition - its container name, in particular - can change on a later client reconnect
    /// (a rename) while this activation is never told: the client-side reducer re-registering its own
    /// definition is a deliberate no-op when that definition is unchanged, which it usually is, and even
    /// when it is not, re-registration resubscribes the observer rather than reaching into every partition
    /// activation's cached pipeline. Without a bound, a pipeline built against a superseded container name
    /// keeps writing to it for as long as the activation lives. A short, bounded staleness window costs one
    /// extra read-model lookup per window on an already cross-grain call; the default favors bounded
    /// staleness over added work on every batch.
    /// </remarks>
    internal static readonly TimeSpan PipelineRefreshInterval = TimeSpan.FromMinutes(1);

    readonly ClientObserverSubscriberMetrics _metrics = new(options?.Value?.Telemetry.MetricNames ?? MetricNames.Legacy);
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    ObserverKey _key = ObserverKey.NotSet;
    IReducerPipeline? _pipeline;
    IProjectionChangesetNotifier _changesetNotifier = default!;
    DateTimeOffset _pipelineBuiltAt = DateTimeOffset.MinValue;
    long _comparedAnnouncement;

    /// <summary>
    /// Gets the limit on warnings about impossible observations.
    /// </summary>
    internal SuspectedSkipWarningLimiter ImpossibleObservationWarnings { get; init; } = ImpossibleObservations.SharedWarningLimiter;

    /// <inheritdoc/>
    public Task Drain() => Task.CompletedTask;

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        (_key, _) = this.GetKeys();
        _changesetNotifier = GrainFactory.GetGrain<IProjectionChangesetNotifier>(new ProjectionChangesetNotifierKey(_key.ObserverId, _key.EventStore, _key.Namespace));
        await HandlePipeline();
    }

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        if (context.Rebuild is { } rebuild)
        {
            return await OnNextInRebuild(partition, events as IReadOnlyList<AppendedEvent> ?? [.. events], rebuild, context);
        }

        return await DeliverWithinBounds(partition, events, context, page => DeliverPartition(partition, page, context));
    }

    /// <summary>
    /// Reports only what the read model actually holds.
    /// </summary>
    /// <remarks>
    /// A reducer folds a whole batch into one state, and the pipeline writes that state only for a successful result.
    /// A failed result can still report a successful prefix of the batch as handled, but nothing of that prefix was
    /// written. Passing it on would move the observer past events the read model never received, and recovery would
    /// then start from the failing event on top of the stale state - losing the prefix's fold for good. Reporting no
    /// events as handled makes the observer record the failure at the batch's first event, so every path that drives
    /// this subscriber - live handling, catch-up, replay and retry - starts the batch over from the stored state.
    /// </remarks>
    /// <param name="result">The <see cref="ObserverSubscriberResult"/> the client reported.</param>
    /// <param name="events">The events the client was asked to reduce.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> to report to the observer.</returns>
    static ObserverSubscriberResult AsHandledByThePipeline(ObserverSubscriberResult result, IEnumerable<AppendedEvent> events) =>
        result.State switch
        {
            ObserverSubscriberState.Ok => result,

            // A reducer writes no state for a deferred batch either, so the whole batch is delivered again.
            ObserverSubscriberState.Deferred => result.WithNothingHandled().ResumingDeferralWithin(events),
            _ => result with { LastSuccessfulObservation = EventSequenceNumber.Unavailable }
        };

    static ObserverSubscriberResult WithSinkFailurePosition(
        ObserverSubscriberResult result, Key partition, IReadOnlyList<AppendedEvent> batch, Storage.Sinks.FailedPartition? failure)
    {
        if (failure is null)
        {
            return result;
        }

        // No event in the failed delivery is marked handled, so retry from its start or an earlier failure.
        var first = batch.Count > 0 ? batch[0].Context.SequenceNumber : EventSequenceNumber.Unavailable;
        return result with { FailedPartition = partition, FailedAt = Math.Min(first.Value, failure.EventSequenceNumber.Value) };
    }

    ObserverSubscriberResult RefuseImpossibleObservation(Key partition, ObserverSubscriberResult result, IEnumerable<AppendedEvent> events)
    {
        var first = events.FirstOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;
        var last = events.LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;
        if (!result.HasImpossibleObservation(first, last)) return result;

        if (ImpossibleObservationWarnings.TryAdmit(out var suppressed))
        {
            logger.ImpossibleObservationReported(_key.ObserverId, _key.EventStore, _key.Namespace, partition, result.LastSuccessfulObservation, first, last, suppressed);
        }

        return result.WithNothingHandled();
    }

    /// <summary>
    /// Gets the bounds of the pages the connection receives: the bounds the client declared, capped by the kernel's maximums.
    /// </summary>
    /// <remarks>
    /// A partition split across pages is reduced page by page, each from the state the page before it wrote. A page holds
    /// the state of every partition in it as well as its events, so the size of each state counts toward the byte bound,
    /// estimated from the size it had when it was last reduced (see <see cref="StateSizeOf"/>).
    /// </remarks>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> of the delivery.</param>
    /// <returns>The <see cref="PageBounds"/>; unbounded for a client that did not declare page delivery.</returns>
    async Task<PageBounds> PageBoundsFor(ObserverSubscriberContext context) => (await ResolveBounds(context)).Bounds;

    async Task<(PageBounds Bounds, bool Legacy)> ResolveBounds(ObserverSubscriberContext context)
    {
        if (context.Metadata is not ConnectedClient connectedClient)
        {
            return (PageBounds.Unbounded, false);
        }

        if (reducerMediator.GetPageDelivery(_key.ObserverId, connectedClient.ConnectionId, _key.EventStore, _key.Namespace) is not { } declared)
        {
            var legacyBounds = await LegacyCallBoundsFor(context);
            return (legacyBounds, legacyBounds.IsBounded);
        }

        // Read for every delivery, like the job cursor reads its bounds, so a changed setting takes effect without a restart.
        var configuration = configurationProvider is null ? new Observers() : await configurationProvider.GetFor(_key);
        return (PageBounds.For(declared, configuration), false);
    }

    /// <summary>
    /// Gets the byte bound of a call to a client that declared no page delivery, applied to the calls the jobs make only.
    /// </summary>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> of the delivery.</param>
    /// <returns>The <see cref="PageBounds"/>; unbounded unless the switch is on and the call comes from a job.</returns>
    async Task<PageBounds> LegacyCallBoundsFor(ObserverSubscriberContext context)
    {
        if (context.Origin is not (ObservationOrigin.CatchUp or ObservationOrigin.Replay or ObservationOrigin.Retry) || configurationProvider is null)
        {
            return PageBounds.Unbounded;
        }

        try
        {
            var configuration = await configurationProvider.GetFor(_key);
            return configuration.BoundCallsWithoutPageDelivery ? PageBounds.BytesOnly(configuration.MaxBytesPerSubscriberCall) : PageBounds.Unbounded;
        }
        catch (Exception)
        {
            // This path read no configuration before the switch existed: not knowing it is no reason to fail a delivery, so treat it as off.
            return PageBounds.Unbounded;
        }
    }

    /// <summary>
    /// Gets the size the state of a partition had when it was last reduced, zero when it is not known.
    /// </summary>
    /// <param name="partition">The <see cref="Key"/> of the partition.</param>
    /// <returns>The estimated size in bytes.</returns>
    long StateSizeOf(Key partition) => _pipeline?.StateSizeOf(partition) ?? 0;

    async Task<ObserverSubscriberResult> DeliverWithinBounds(
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        Func<IEnumerable<AppendedEvent>, Task<ObserverSubscriberResult>> deliver)
    {
        var (bounds, legacy) = await ResolveBounds(context);

        // A call the job already sliced by content is not split again by the size of the state: the calls of one delivery would
        // share its deadline, and a later call timing out would lose the progress an earlier one committed.
        return await BoundedPageDelivery.Deliver(bounds, events, deliver, legacy ? 0 : StateSizeOf(partition));
    }

    async Task<ObserverSubscriberResult> DeliverPartition(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context, RebuildSession? rebuild = null)
    {
        var deliveryWait = new ClientDeliveryWait(_clock, logger, _key, partition, _metrics);
        if (!await PrepareDelivery(deliveryWait, context))
        {
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Delivery expired before dispatch");
        }

        foreach (var @event in events)
        {
            logger.EventReceived(
                _key.ObserverId,
                _key.EventStore,
                _key.Namespace,
                @event.Context.EventType.Id,
                _key.EventSequenceId,
                @event.Context.SequenceNumber);
        }

        if (context.Metadata is not ConnectedClient connectedClient)
        {
            throw new MissingStateForReducerSubscriber(_key.ObserverId);
        }

        var batch = events as IReadOnlyList<AppendedEvent> ?? events.ToArray();
        var rehearsal = await InRehearsal(partition, batch, context.Origin);
        if (rehearsal.Settled is { } settled)
        {
            return settled;
        }

        var tcs = new TaskCompletionSource<ObserverSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var reducerContext = new ReducerContext(
                rehearsal.Events,
                partition);

            // Nobody is told about a rebuild until it is committed.
            var pipeline = rebuild is null ? _pipeline : _pipeline?.OnSink(rebuild.Sink);
            if (context is { RetriesFailedPartition: true, RetryPosition: { IsActualValue: true } position } && rebuild is null && pipeline is ReducerPipeline retryPipeline &&
                rehearsal.Events.Count > 0 &&
                await retryPipeline.PositionRefusingRetry(position, rehearsal.Events[^1].Context.SequenceNumber) is { } storedPosition)
            {
                return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, ObserverSubscriberResult.RefusedRetryReason) with
                {
                    RefusedRetry = (rehearsal.Events[0].Context.SequenceNumber, storedPosition)
                };
            }

            var createNotification = rebuild is null && await IsWatched();
            var notification = pipeline is null ? null : await pipeline.Reduce(reducerContext, CreateReducerDelegate(reducerContext, connectedClient, context, tcs), createNotification);
            return ProductionEventsInRehearsals.Settled(await NotifyChange(await tcs.Task, notification), rehearsal.Events, batch);
        }
        catch (AbandonedDeliveryDiscarded)
        {
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Abandoned delivery result discarded");
        }
        catch (TaskCanceledException)
        {
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Task was cancelled");
        }
        catch (ReducerSinkWriteFailed failed)
        {
            return await RecordSinkWriteFailures(partition, batch, failed, tcs.Task);
        }
    }

    async Task<bool> IsWatched()
    {
        try
        {
            return await _changesetNotifier.HasSubscribers();
        }
        catch (Exception)
        {
            // Not knowing is not a reason to drop a notification somebody may be waiting for.
            return true;
        }
    }

    async Task<ObserverSubscriberResult> NotifyChange(ObserverSubscriberResult result, ReadModelChangeNotification? notification)
    {
        if (result.State != ObserverSubscriberState.Ok || notification is null) return result;

        try
        {
            await _changesetNotifier.Notify(_key.Namespace, notification.ReadModelKey, notification.ReadModel, notification.Change);
            return result;
        }
        catch (Exception ex)
        {
            logger.NotificationFailed(ex, _key.ObserverId, _key.EventStore, _key.Namespace);
            return result;
        }
    }

    async Task<bool> PrepareDelivery(ClientDeliveryWait deliveryWait, ObserverSubscriberContext context)
    {
        if (deliveryWait.Expired(context)) return false;
        if (_clock.GetUtcNow() - _pipelineBuiltAt >= PipelineRefreshInterval)
        {
            await HandlePipeline();
        }

        await FollowAnnouncedReadModel();
        return true;
    }

    /// <summary>
    /// Rebuilds the pipeline when this server was told that the read model's definition is another than the one the pipeline was
    /// built from. Compared once per announcement, and noted only after the rebuild, so a failed rebuild is tried again.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task FollowAnnouncedReadModel()
    {
        if (announcedReadModels is null || !announcedReadModels.TryGet(_key.EventStore, State.ReadModel, out var announcement, out var definition)) return;
        if (announcement == _comparedAnnouncement) return;

        if (!ReadModels.ReadModelDefinitions.AreEqual(_pipeline?.ReadModel, definition))
        {
            await HandlePipeline();
        }

        _comparedAnnouncement = announcement;
    }

    ReducerDelegate CreateReducerDelegate(ReducerContext reduction, ConnectedClient client, ObserverSubscriberContext context, TaskCompletionSource<ObserverSubscriberResult> completion) =>
        async (events, initialState) =>
        {
            var deliveryWait = new ClientDeliveryWait(_clock, logger, _key, reduction.Key, _metrics);

            // Pipeline setup can itself outlive the caller's deadline. Never dispatch a queued ghost.
            if (deliveryWait.Expired(context))
            {
                throw new AbandonedDeliveryDiscarded();
            }
            var reducerSubscriberResultTCS = new TaskCompletionSource<ReducerSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                reducerMediator.OnNext(
                    _key.ObserverId,
                    client.ConnectionId,
                    _key.EventStore,
                    _key.Namespace,
                    new(reduction.Key, events, initialState)
                    {
                        DeliverWithin = context.RemainingDeliveryTime(_clock),
                        Origin = context.Origin,
                        TraceParent = context.TraceParent
                    },
                    reducerSubscriberResultTCS);

                var result = await deliveryWait.For(reducerSubscriberResultTCS.Task, result => result.ObserverResult, context);
                completion.SetResult(AsHandledByThePipeline(RefuseImpossibleObservation(reduction.Key, result.ObserverResult, events), events));
                return result;
            }
            finally
            {
                reducerSubscriberResultTCS.TrySetCanceled();
            }
        };

    /// <summary>
    /// Records every partition a sink write reported as failed.
    /// </summary>
    /// <remarks>
    /// A bulk flush can drop other partitions' writes along with this one's. Those are recorded as failed so they are
    /// retried; this partition fails only when its own write is among them, otherwise its result stands.
    /// </remarks>
    /// <param name="partition">The partition being reduced.</param>
    /// <param name="batch">The original batch delivered for the partition.</param>
    /// <param name="failed">The <see cref="ReducerSinkWriteFailed"/> carrying the failures.</param>
    /// <param name="result">The result the client reported for this partition.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> to report to the observer.</returns>
    async Task<ObserverSubscriberResult> RecordSinkWriteFailures(Key partition, IReadOnlyList<AppendedEvent> batch, ReducerSinkWriteFailed failed, Task<ObserverSubscriberResult> result)
    {
        bool IsOwnFailure(Storage.Sinks.FailedPartition failure) => Equals(failure.EventSourceId.Value, partition.Value);
        await RecordFailedPartitions([.. failed.FailedPartitions.Where(failure => !IsOwnFailure(failure))]);

        var ownFailure = failed.FailedPartitions.Where(IsOwnFailure).MinBy(failure => failure.EventSequenceNumber.Value);
        if (ownFailure is null && result.IsCompleted)
        {
            return await result;
        }

        return WithSinkFailurePosition(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, failed.Message), partition, batch, ownFailure);
    }

    /// <summary>
    /// Records partitions outside the delivery whose writes a shared bulk flush reported as failed, so they are retried.
    /// </summary>
    /// <param name="failures">The <see cref="Storage.Sinks.FailedPartition"/> instances to record.</param>
    /// <returns>Awaitable task.</returns>
    async Task RecordFailedPartitions(Storage.Sinks.FailedPartition[] failures)
    {
        if (failures.Length == 0)
        {
            return;
        }

        var observer = GrainFactory.GetGrain<IObserver>(new ObserverKey(_key.ObserverId, _key.EventStore, _key.Namespace, _key.EventSequenceId));
        foreach (var failure in failures)
        {
            await observer.PartitionFailed(
                failure.EventSourceId,
                failure.EventSequenceNumber,
                [ReducerSinkWriteFailed.MessageFor(failure)],
                string.Empty,
                FailureKind.Handling);
        }
    }

    async Task HandlePipeline()
    {
        _pipeline = await reducerPipelineFactory.Create(_key.EventStore, _key.Namespace, State);
        _pipelineBuiltAt = _clock.GetUtcNow();
    }
}
