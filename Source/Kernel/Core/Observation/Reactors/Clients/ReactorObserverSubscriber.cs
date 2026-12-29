// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation.Placement;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.Reactors.Clients;

/// <summary>
/// Represents an implementation of <see cref="IReactorObserverSubscriber"/>.
/// </summary>
/// <remarks>
/// We want this grain to be local to its activation. When a client connects, the service instance that
/// receives the connection will activate this grain and we then want it to be local to that service instance
/// and not perform a network hop. The <see cref="ObserverKey"/> contains a <see cref="ConnectionId"/> which
/// will make the observer unique per connection, helping us to achieve this.
/// </remarks>
/// <param name="reactorMediator"><see cref="IReactorMediator"/> for notifying actual clients.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="timeProvider">The delivery clock.</param>
/// <param name="options">The telemetry configuration.</param>
/// <param name="configurationProvider">The <see cref="IConfigurationForObserverProvider"/> holding the kernel's page maximums, read for every delivery.</param>
[ConnectedObserverPlacement]
public class ReactorObserverSubscriber(
    IReactorMediator reactorMediator,
    ILogger<ReactorObserverSubscriber> logger,
    TimeProvider? timeProvider = null,
    IOptions<ChronicleOptions>? options = null,
    IConfigurationForObserverProvider? configurationProvider = null) : Grain, IReactorObserverSubscriber, IReactorPageObserverSubscriber
{
    readonly ClientObserverSubscriberMetrics _metrics = new(options?.Value?.Telemetry.MetricNames ?? MetricNames.Legacy);
    readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    ObserverKey _key = ObserverKey.NotSet;

    /// <summary>
    /// Gets the limit on warnings about impossible observations.
    /// </summary>
    internal SuspectedSkipWarningLimiter ImpossibleObservationWarnings { get; init; } = ImpossibleObservations.SharedWarningLimiter;

    /// <inheritdoc/>
    public Task Drain() => Task.CompletedTask;

    /// <inheritdoc/>
    public override Task OnActivateAsync(CancellationToken cancellationToken)
    {
        (_key, _) = this.GetKeys();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<ObserverSubscriberResult> OnNext(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context) =>
        await BoundedPageDelivery.Deliver(await PageBoundsFor(context), events, page => DeliverPartition(partition, page, context));

    /// <inheritdoc/>
    public async Task<ObserverPageResult> OnNextPartitions(IReadOnlyList<ObserverPartitionBatch> batches, ObserverSubscriberContext context) =>
        await BoundedPageDelivery.Deliver(await PageBoundsFor(context), batches, page => DeliverPartitions(page, context));

    static ObserverPageResult Settled(IReadOnlyList<ObserverPartitionBatch> batches, ObserverSubscriberResult result) =>
        new(batches.ToDictionary(_ => _.Partition, _ => result));

    /// <summary>
    /// Corrects a failed call against the events it sent, as only the caller of a split delivery sees more events than these.
    /// </summary>
    /// <param name="result">The <see cref="ObserverSubscriberResult"/> the client reported.</param>
    /// <param name="events">The events sent in the call.</param>
    /// <returns>The result, with the last handled event corrected when the call failed.</returns>
    static ObserverSubscriberResult KeepingTheFailedEvent(ObserverSubscriberResult result, IEnumerable<AppendedEvent> events) =>
        result.State == ObserverSubscriberState.Failed
            ? result with { LastSuccessfulObservation = FailedDelivery.LastHandled(result.LastSuccessfulObservation, [.. events]) }
            : result;

    /// <summary>
    /// Gets the bounds of the pages the connection receives: the bounds the client declared, capped by the kernel's maximums.
    /// </summary>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> of the delivery.</param>
    /// <returns>The <see cref="PageBounds"/>; unbounded for a client that did not declare page delivery.</returns>
    async Task<PageBounds> PageBoundsFor(ObserverSubscriberContext context)
    {
        if (context.Metadata is not ConnectedClient connectedClient ||
            reactorMediator.GetPageDelivery(_key.ObserverId, connectedClient.ConnectionId, _key.EventStore, _key.Namespace) is not { } declared)
        {
            return PageBounds.Unbounded;
        }

        // Read for every delivery, like the job cursor reads its bounds, so a changed setting takes effect without a restart.
        var configuration = configurationProvider is null ? new Observers() : await configurationProvider.GetFor(_key);
        return PageBounds.For(declared, configuration);
    }

    async Task<ObserverSubscriberResult> DeliverPartition(Key partition, IEnumerable<AppendedEvent> events, ObserverSubscriberContext context)
    {
        var deliveryWait = new ClientDeliveryWait(_clock, logger, _key, partition, _metrics);
        if (deliveryWait.Expired(context))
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
            throw new MissingStateForReactorSubscriber(_key.ObserverId);
        }
        var tcs = new TaskCompletionSource<ObserverSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            reactorMediator.OnNext(_key.ObserverId, connectedClient.ConnectionId, _key.EventStore, _key.Namespace, partition, events, tcs, context.RemainingDeliveryTime(_clock), context.Origin, context.TraceParent);
            var result = await deliveryWait.For(tcs.Task, result => result, context);
            return KeepingTheFailedEvent(RefuseImpossibleObservation(partition, result, events, context.Origin), events).ResumingDeferralWithin(events);
        }
        catch (AbandonedDeliveryDiscarded)
        {
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Abandoned delivery result discarded");
        }
        catch (TaskCanceledException taskCanceledException)
        {
            logger.OnNextException(taskCanceledException, _key.ObserverId, _key.EventStore, _key.Namespace);
            return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Task was cancelled");
        }
        finally
        {
            tcs.TrySetCanceled();
        }
    }

    async Task<ObserverPageResult> DeliverPartitions(IReadOnlyList<ObserverPartitionBatch> batches, ObserverSubscriberContext context)
    {
        var deliveryWait = new ClientDeliveryWait(_clock, logger, _key, ObserverSubscriberKey.AllPartitions, _metrics);
        if (deliveryWait.Expired(context))
        {
            return Settled(batches, ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Delivery expired before dispatch"));
        }

        if (context.Metadata is not ConnectedClient connectedClient)
        {
            throw new MissingStateForReactorSubscriber(_key.ObserverId);
        }

        foreach (var @event in batches.SelectMany(_ => _.Events))
        {
            logger.EventReceived(
                _key.ObserverId,
                _key.EventStore,
                _key.Namespace,
                @event.Context.EventType.Id,
                _key.EventSequenceId,
                @event.Context.SequenceNumber);
        }

        var completions = batches.ToDictionary(_ => _.Partition, _ => new TaskCompletionSource<ObserverSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously));
        try
        {
            reactorMediator.OnNextPage(_key.ObserverId, connectedClient.ConnectionId, _key.EventStore, _key.Namespace, batches, completions, context.RemainingDeliveryTime(_clock), context.Origin, context.TraceParent);
            var results = await deliveryWait.For(Task.WhenAll(completions.Select(async _ => (_.Key, Result: await _.Value.Task))), answers => answers.Length > 0 ? answers[0].Result : ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable), context);
            return new(batches.ToDictionary(_ => _.Partition, _ => KeepingTheFailedEvent(RefuseImpossibleObservation(_.Partition, results.First(r => r.Key.Equals(_.Partition)).Result, _.Events, context.Origin), _.Events).ResumingDeferralWithin(_.Events)));
        }
        catch (AbandonedDeliveryDiscarded)
        {
            return Settled(batches, ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Abandoned delivery result discarded"));
        }
        catch (TaskCanceledException taskCanceledException)
        {
            logger.OnNextException(taskCanceledException, _key.ObserverId, _key.EventStore, _key.Namespace);
            return Settled(batches, ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Task was cancelled"));
        }
        finally
        {
            foreach (var completion in completions.Values)
            {
                completion.TrySetCanceled();
            }
        }
    }

    ObserverSubscriberResult RefuseImpossibleObservation(Key partition, ObserverSubscriberResult result, IEnumerable<AppendedEvent> events, ObservationOrigin origin)
    {
        var first = events.FirstOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;
        var last = events.LastOrDefault()?.Context.SequenceNumber ?? EventSequenceNumber.Unavailable;
        if (!result.HasImpossibleObservation(first, last)) return result;

        if (ImpossibleObservationWarnings.TryAdmit(out var suppressed))
        {
            logger.ImpossibleObservationReported(_key.ObserverId, _key.EventStore, _key.Namespace, partition, result.LastSuccessfulObservation, first, last, suppressed);
        }

        return result.Refused(origin, first, last);
    }
}
