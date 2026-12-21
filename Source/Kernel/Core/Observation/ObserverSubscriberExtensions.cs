// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Observation.Webhooks;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Extension methods for <see cref="IObserverSubscriber"/>.
/// </summary>
public static class ObserverSubscriberExtensions
{
    /// <summary>
    /// The most events handed to an <see cref="IUnpartitionedObserverSubscriber"/> in one call.
    /// </summary>
    /// <remarks>
    /// An unpartitioned subscriber is one activation for every partition, and it handles a batch event by event,
    /// each one a read-modify-write against a document the partitions share. Without a bound on the batch, the time a
    /// call takes grows with the partition, and no timeout is the right size for a partition of any length. With it,
    /// the work behind one answer is bounded, so the timeout means what it says.
    /// </remarks>
    internal const int MaximumEventsPerUnpartitionedCall = 20;

    static readonly MethodInfo _onNext = typeof(IObserverSubscriber).GetMethod(nameof(IObserverSubscriber.OnNext))!;
    static readonly MethodInfo _onNextPage = typeof(IObserverPageSubscriber).GetMethod(nameof(IObserverPageSubscriber.OnNextPage))!;
    static readonly MethodInfo _onNextPartitions = typeof(IObserverPartitionPageSubscriber).GetMethod(nameof(IObserverPartitionPageSubscriber.OnNextPartitions))!;

    static readonly UnpartitionedGates _unpartitionedGates = new();

    /// <summary>
    /// Hand a partition's events to the subscriber, giving up on the answer once the timeout elapses.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverSubscriber"/> to hand the events to.</param>
    /// <param name="timeout">How long to wait for an answer. Anything at or below zero waits indefinitely.</param>
    /// <param name="partition">The <see cref="Key">partition</see> the events belong to.</param>
    /// <param name="events">The <see cref="AppendedEvent">events</see> to hand over.</param>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> for the call.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/> for cancelling the wait.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> the subscriber answered with.</returns>
    /// <exception cref="SubscriberCallTimedOut">Thrown when the subscriber does not answer within the timeout.</exception>
    /// <remarks>
    /// Every path that delivers to a subscriber goes through here, so they all bound the wait the same way and report
    /// the same named failure when it elapses. Webhooks cancel and drain their HTTP call before returning. Other
    /// subscribers retain the existing behavior: giving up abandons the wait rather than the work - the subscriber is a
    /// grain and keeps processing the batch - so this bounds how long the caller is held, not how long the subscriber
    /// runs. That is what makes it safe to shorten: the events are redelivered on the partition's retry, and a
    /// subscriber that eventually finishes the abandoned batch has done work that is idempotent by design.
    /// </remarks>
    public static Task<ObserverSubscriberResult> OnNextWithin(
        this IObserverSubscriber subscriber,
        TimeSpan timeout,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        CancellationToken cancellationToken = default) =>
        subscriber.OnNextWithin(timeout, partition, events, context, default, cancellationToken);

    /// <summary>
    /// Hands a whole page to a subscriber without the unpartitioned live-delivery cap.
    /// </summary>
    /// <param name="subscriber">The page subscriber.</param>
    /// <param name="timeout">How long to wait; zero or less waits indefinitely.</param>
    /// <param name="events">The ordered page.</param>
    /// <param name="context">The subscriber context.</param>
    /// <param name="cancellationToken">Cancellation of the wait, not the grain's work.</param>
    /// <returns>The subscriber result.</returns>
    /// <exception cref="SubscriberCallTimedOut">The subscriber did not finish within the timeout.</exception>
    public static Task<ObserverSubscriberResult> OnNextPageWithin(
        this IObserverPageSubscriber subscriber,
        TimeSpan timeout,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        CancellationToken cancellationToken = default) =>
        subscriber.OnNextPageWithin(timeout, events, context, default, cancellationToken);

    /// <summary>
    /// Hands a page of events spanning partitions to a subscriber and waits for its answer within the timeout.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverPartitionPageSubscriber"/> to hand the page to.</param>
    /// <param name="timeout">How long to wait. Zero or less waits without a deadline.</param>
    /// <param name="batches">The partition batches of the page.</param>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> for the delivery.</param>
    /// <returns>The <see cref="ObserverPageResult"/> with one result per partition.</returns>
    /// <exception cref="SubscriberCallTimedOut">Thrown when the subscriber does not answer within the timeout.</exception>
    public static Task<ObserverPageResult> OnNextPartitionsWithin(
        this IObserverPartitionPageSubscriber subscriber,
        TimeSpan timeout,
        IReadOnlyList<ObserverPartitionBatch> batches,
        ObserverSubscriberContext context) =>
        subscriber.OnNextPartitionsWithin(timeout, batches, context, default);

    /// <summary>
    /// Gets the keys for the subscriber.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverSubscriber"/>.</param>
    /// <returns><see cref="ObserverKey"/> and <see cref="ObserverSubscriberKey"/>.</returns>
    public static (ObserverKey ObserverKey, ObserverSubscriberKey ObserverSubscriberKey) GetKeys(
        this IObserverSubscriber subscriber)
    {
        var subscriberKey = ObserverSubscriberKey.Parse(subscriber.GetPrimaryKeyString());
        var observerKey = new ObserverKey(subscriberKey.ObserverId, subscriberKey.EventStore, subscriberKey.Namespace, subscriberKey.EventSequenceId);
        return (observerKey, subscriberKey);
    }

    /// <summary>
    /// Hand a partition's events to the subscriber, giving up on the answer once the timeout elapses.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverSubscriber"/> to hand the events to.</param>
    /// <param name="timeout">How long to wait for an answer. Anything at or below zero waits indefinitely.</param>
    /// <param name="partition">The <see cref="Key">partition</see> the events belong to.</param>
    /// <param name="events">The <see cref="AppendedEvent">events</see> to hand over.</param>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> for the call.</param>
    /// <param name="measurement">Optional telemetry for each dispatch.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/> for cancelling the wait.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> the subscriber answered with.</returns>
    /// <exception cref="SubscriberCallTimedOut">Thrown when the subscriber does not answer within the timeout.</exception>
    /// <remarks>
    /// Every path that delivers to a subscriber goes through here, so they all bound the wait the same way and report
    /// the same named failure when it elapses. Webhooks cancel and drain their HTTP call before returning. Other
    /// subscribers retain the existing behavior: giving up abandons the wait rather than the work - the subscriber is a
    /// grain and keeps processing the batch - so this bounds how long the caller is held, not how long the subscriber
    /// runs. That is what makes it safe to shorten: the events are redelivered on the partition's retry, and a
    /// subscriber that eventually finishes the abandoned batch has done work that is idempotent by design.
    /// </remarks>
    internal static async Task<ObserverSubscriberResult> OnNextWithin(
        this IObserverSubscriber subscriber,
        TimeSpan timeout,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        // Copies of production's events in a live rehearsal reach only subscribers that build read models.
        if (ProductionEventsInRehearsals.AreHiddenFrom(subscriber) && ProductionEventsInRehearsals.Holds(events))
        {
            var batch = events.ToArray();
            var delivered = ProductionEventsInRehearsals.Without(batch);
            if (delivered.Count == 0)
            {
                return ObserverSubscriberResult.Ok(batch[^1].Context.SequenceNumber);
            }

            var result = await OnNextWithinBounds(subscriber, timeout, partition, delivered, context, measurement, cancellationToken);
            return ProductionEventsInRehearsals.Settled(result, delivered, batch);
        }

        return await OnNextWithinBounds(subscriber, timeout, partition, events, context, measurement, cancellationToken);
    }

    /// <summary>
    /// Hands a whole page to a subscriber without the unpartitioned live-delivery cap.
    /// </summary>
    /// <param name="subscriber">The page subscriber.</param>
    /// <param name="timeout">How long to wait; zero or less waits indefinitely.</param>
    /// <param name="events">The ordered page.</param>
    /// <param name="context">The subscriber context.</param>
    /// <param name="measurement">Optional telemetry for each dispatch.</param>
    /// <param name="cancellationToken">Cancellation of the wait, not the grain's work.</param>
    /// <returns>The subscriber result.</returns>
    /// <exception cref="SubscriberCallTimedOut">The subscriber did not finish within the timeout.</exception>
    internal static async Task<ObserverSubscriberResult> OnNextPageWithin(
        this IObserverPageSubscriber subscriber,
        TimeSpan timeout,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        if (ProductionEventsInRehearsals.AreHiddenFrom(subscriber) && ProductionEventsInRehearsals.Holds(events))
        {
            var batch = events.ToArray();
            var delivered = ProductionEventsInRehearsals.Without(batch);
            if (delivered.Count == 0)
            {
                return ObserverSubscriberResult.Ok(batch[^1].Context.SequenceNumber);
            }

            var result = await OnNextPageWithinBounds(subscriber, timeout, delivered, context, measurement, cancellationToken);
            return ProductionEventsInRehearsals.Settled(result, delivered, batch);
        }

        return await OnNextPageWithinBounds(subscriber, timeout, events, context, measurement, cancellationToken);
    }

    /// <summary>
    /// Hands a page of events spanning partitions to a subscriber and waits for its answer within the timeout.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverPartitionPageSubscriber"/> to hand the page to.</param>
    /// <param name="timeout">How long to wait. Zero or less waits without a deadline.</param>
    /// <param name="batches">The partition batches of the page.</param>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> for the delivery.</param>
    /// <param name="measurement">Optional telemetry for each dispatch.</param>
    /// <param name="cancellationToken">Cancellation of the wait, not the grain's work.</param>
    /// <returns>The <see cref="ObserverPageResult"/> with one result per partition.</returns>
    /// <exception cref="SubscriberCallTimedOut">Thrown when the subscriber does not answer within the timeout.</exception>
    internal static async Task<ObserverPageResult> OnNextPartitionsWithin(
        this IObserverPartitionPageSubscriber subscriber,
        TimeSpan timeout,
        IReadOnlyList<ObserverPartitionBatch> batches,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken = default)
    {
        if (!ProductionEventsInRehearsals.AreHiddenFrom(subscriber) || !batches.Any(_ => ProductionEventsInRehearsals.Holds(_.Events)))
        {
            return await OnNextPartitionsWithinBounds(subscriber, timeout, batches, context, measurement, cancellationToken);
        }

        var delivered = batches.Select(_ => new ObserverPartitionBatch(_.Partition, ProductionEventsInRehearsals.Without(_.Events))).ToArray();
        var toDeliver = delivered.Where(_ => _.Events.Count > 0).ToArray();
        var answered = toDeliver.Length == 0 ? new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>()) : await OnNextPartitionsWithinBounds(subscriber, timeout, toDeliver, context, measurement, cancellationToken);
        var results = new Dictionary<Key, ObserverSubscriberResult>();
        for (var index = 0; index < batches.Count; index++)
        {
            var batch = batches[index];
            var seen = delivered[index].Events;
            if (seen.Count == 0)
            {
                results[batch.Partition] = batch.Events.Count == 0
                    ? ObserverSubscriberResult.Ok(EventSequenceNumber.Unavailable)
                    : ObserverSubscriberResult.Ok(batch.Events[^1].Context.SequenceNumber);
            }
            else if (answered.Results.TryGetValue(batch.Partition, out var result))
            {
                results[batch.Partition] = ProductionEventsInRehearsals.Settled(result, seen, batch.Events);
            }
        }

        return new(results);
    }

    /// <summary>
    /// Hands events to a webhook subscriber, cancelling and draining the HTTP call once the delivery deadline elapses.
    /// </summary>
    /// <param name="subscriber">The <see cref="IWebhookObserverSubscriber"/> to hand the events to.</param>
    /// <param name="deliveryDeadline">The <see cref="WebhookDeliveryDeadline"/> bounding the call; a timeout at or below zero waits indefinitely.</param>
    /// <param name="partition">The <see cref="Key">partition</see> the events belong to.</param>
    /// <param name="events">The <see cref="AppendedEvent">events</see> to hand over.</param>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> for the call.</param>
    /// <param name="cancellationToken">Cancellation of the wait.</param>
    /// <param name="measurement">Optional telemetry for the dispatch and drain.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> the subscriber answered with.</returns>
    /// <exception cref="SubscriberCallTimedOut">Thrown when the subscriber does not answer before the deadline.</exception>
    /// <exception cref="SubscriberResponseTimedOut">Thrown when Orleans gives up waiting for the dispatch or drain.</exception>
    internal static async Task<ObserverSubscriberResult> OnNextWebhook(
        IWebhookObserverSubscriber subscriber,
        WebhookDeliveryDeadline deliveryDeadline,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        CancellationToken cancellationToken,
        SubscriberCallMeasurement measurement = default)
    {
        using var timeoutCancellation = new CancellationTokenSource(deliveryDeadline.Timeout > TimeSpan.Zero ? deliveryDeadline.Timeout : Timeout.InfiniteTimeSpan, deliveryDeadline.Clock);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCancellation.Token);

        var started = Stopwatch.GetTimestamp();
        ObserverSubscriberResult result;
        try
        {
            // Orleans can cancel the caller's task before the remote turn has unwound. The non-interleavable
            // Drain turn is a completion barrier on that same activation; do not release a timed-out delivery
            // until it has crossed the barrier.
            try
            {
                result = await subscriber.OnNext(partition, events, context, deadline.Token);
            }
            catch (Exception exception)
            {
                var elapsed = Stopwatch.GetElapsedTime(started);
                var timedOut = IsWebhookDeadlineCancellation(exception, deadline, cancellationToken);
                await deadline.CancelAsync();
                await DrainWebhook(subscriber, partition, deliveryDeadline.Timeout);
                if (timedOut)
                {
                    throw new SubscriberCallTimedOut(deliveryDeadline.Timeout);
                }

                if (IsUnclassifiedTimeout(exception))
                {
                    throw new SubscriberResponseTimedOut(partition, elapsed, deliveryDeadline.Timeout, exception);
                }

                throw;
            }

            if (deadline.IsCancellationRequested)
            {
                await DrainWebhook(subscriber, partition, deliveryDeadline.Timeout);
            }

            CheckWebhookDeadline(deliveryDeadline.Timeout, deadline, cancellationToken);
        }
        catch (Exception exception)
        {
            measurement.Record(started, exception);
            throw;
        }

        measurement.Record(started, result);
        return result;
    }

    /// <summary>
    /// Waits for a subscriber call to answer, telling the configured subscriber timeout apart from Orleans giving up on the call.
    /// </summary>
    /// <param name="call">The grain call in flight.</param>
    /// <param name="timeout">The configured subscriber timeout; zero or less waits indefinitely.</param>
    /// <param name="partition">The partition being delivered, for the failure.</param>
    /// <param name="started">The <see cref="Stopwatch"/> timestamp the call was made at.</param>
    /// <param name="cancellationToken">Cancellation of the wait.</param>
    /// <param name="pending">The scope the call was made in.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> the subscriber answered with.</returns>
    /// <exception cref="SubscriberCallTimedOut">The configured subscriber timeout elapsed.</exception>
    /// <exception cref="SubscriberResponseTimedOut">Orleans gave up on the call before the subscriber timeout elapsed.</exception>
    /// <remarks>
    /// Both surface as a <see cref="TimeoutException"/>. The difference is where it comes from: when the call task
    /// itself has faulted, it was Orleans' response timeout; when it is still running, the subscriber timeout elapsed.
    /// The call stops counting as pending whenever the wait ends without an answer. Cancellation abandons the call
    /// without interrupting the subscriber's work.
    /// </remarks>
    internal static async Task<ObserverSubscriberResult> WaitForAnswer(
        Task<ObserverSubscriberResult> call,
        TimeSpan timeout,
        Key partition,
        long started,
        CancellationToken cancellationToken,
        PendingCallScope? pending = null)
    {
        var answered = false;
        try
        {
            var result = timeout <= TimeSpan.Zero
                ? await call.WaitAsync(cancellationToken)
                : await call.WaitAsync(timeout, cancellationToken);
            answered = true;
            return result;
        }
        catch (TimeoutException timeoutException) when (call.IsFaulted)
        {
            throw new SubscriberResponseTimedOut(partition, Stopwatch.GetElapsedTime(started), timeout, timeoutException);
        }
        catch (TimeoutException) when (timeout > TimeSpan.Zero)
        {
            throw new SubscriberCallTimedOut(timeout, pending?.Subject);
        }
        finally
        {
            if (!answered)
            {
                // The call can fault before the wait resumes, or after the wait is abandoned. Observe either fault.
                if (call.IsCompleted)
                {
                    _ = call.Exception;
                }
                else
                {
                    _ = call.ContinueWith(static abandoned => _ = abandoned.Exception, TaskScheduler.Default);
                }

                pending?.Abandon();
            }
        }
    }

    /// <summary>
    /// Gets whether a delivery gate is currently held in memory for the subscriber.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverSubscriber"/> to look for.</param>
    /// <returns>True when a gate is retained for it.</returns>
    internal static bool HasUnpartitionedGateFor(IObserverSubscriber subscriber) => _unpartitionedGates.Has(GateKeyFor(subscriber));

    static PendingCallScope BeginPending(IObserverSubscriber subscriber, PendingCallSubject? subject, MethodInfo method) =>
        PendingCallScope.Begin(subject, subscriber is GrainReference reference ? reference.GrainId : null, method);

    static bool IsWebhookDeadlineCancellation(Exception exception, CancellationTokenSource deadline, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested;

    static bool IsUnclassifiedTimeout(Exception exception) =>
        exception is TimeoutException and not (SubscriberResponseTimedOut or SubscriberCallTimedOut);

    static async Task DrainWebhook(IWebhookObserverSubscriber subscriber, Key partition, TimeSpan timeout)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await subscriber.Drain();
        }
        catch (TimeoutException exception) when (IsUnclassifiedTimeout(exception))
        {
            throw new SubscriberResponseTimedOut(partition, Stopwatch.GetElapsedTime(started), timeout, exception);
        }
    }

    static void CheckWebhookDeadline(TimeSpan timeout, CancellationTokenSource deadline, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (deadline.IsCancellationRequested)
        {
            throw new SubscriberCallTimedOut(timeout);
        }
    }

    /// <summary>
    /// Hands the events to an unpartitioned subscriber a bounded chunk at a time, one caller at a time per silo.
    /// </summary>
    /// <param name="subscriber">The <see cref="IObserverSubscriber"/> to hand the events to.</param>
    /// <param name="timeout">How long to wait for each chunk to be answered.</param>
    /// <param name="partition">The <see cref="Key">partition</see> the events belong to.</param>
    /// <param name="events">The <see cref="AppendedEvent">events</see> to hand over.</param>
    /// <param name="context">The <see cref="ObserverSubscriberContext"/> for the call.</param>
    /// <param name="measurement">Optional telemetry for each dispatch.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/> for cancelling the wait.</param>
    /// <returns>The <see cref="ObserverSubscriberResult"/> of the last call made.</returns>
    /// <remarks>
    /// The timeout starts when a chunk is handed over, not when the caller started waiting for its turn: queuing
    /// behind other partitions' calls is the single activation being shared, not a subscriber that is slow to answer.
    /// A failure or a disconnect stops the delivery there, and reports the progress of the chunks before it.
    /// </remarks>
    static async Task<ObserverSubscriberResult> OnNextInBoundedCalls(
        IObserverSubscriber subscriber,
        TimeSpan timeout,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        var all = events as IReadOnlyList<AppendedEvent> ?? events.ToArray();
        using var gate = _unpartitionedGates.Acquire(GateKeyFor(subscriber));
        var lastSuccessful = EventSequenceNumber.Unavailable;

        for (var offset = 0; offset < all.Count || offset == 0; offset += MaximumEventsPerUnpartitionedCall)
        {
            var chunk = all.Skip(offset).Take(MaximumEventsPerUnpartitionedCall).ToArray();
            ObserverSubscriberResult result;
            await gate.Enter(cancellationToken);
            try
            {
                result = await OnNextWithinOneCall(subscriber, timeout, partition, chunk, context, measurement, cancellationToken);
            }
            finally
            {
                gate.Exit();
            }

            if (result.State != ObserverSubscriberState.Ok)
            {
                return !result.HandledAnyEvents && lastSuccessful.IsActualValue && result.State == ObserverSubscriberState.Failed
                    ? result with { LastSuccessfulObservation = lastSuccessful }
                    : result;
            }

            lastSuccessful = result.LastSuccessfulObservation;
        }

        return ObserverSubscriberResult.Ok(lastSuccessful);
    }

    static async Task<ObserverSubscriberResult> OnNextWithinBounds(
        IObserverSubscriber subscriber,
        TimeSpan timeout,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        if (subscriber is IUnpartitionedObserverSubscriber)
        {
            return await OnNextInBoundedCalls(subscriber, timeout, partition, events, context, measurement, cancellationToken);
        }

        return await OnNextWithinOneCall(subscriber, timeout, partition, events, context, measurement, cancellationToken);
    }

    static async Task<ObserverSubscriberResult> OnNextPageWithinBounds(
        IObserverPageSubscriber subscriber,
        TimeSpan timeout,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        using var pending = BeginPending(subscriber, measurement.Subject, _onNextPage);
        ObserverSubscriberResult result;
        try
        {
            var call = subscriber.OnNextPage(events, context);
            result = await WaitForAnswer(call, timeout, ObserverSubscriberKey.AllPartitions, started, cancellationToken, pending);
        }
        catch (Exception exception)
        {
            if (exception is TimeoutException transportTimeout) SubscriberTimeoutIdentity.Attach(transportTimeout, pending.Subject);
            measurement.Record(started, exception);
            throw;
        }

        measurement.Record(started, result);
        return result;
    }

    static async Task<ObserverPageResult> OnNextPartitionsWithinBounds(
        IObserverPartitionPageSubscriber subscriber,
        TimeSpan timeout,
        IReadOnlyList<ObserverPartitionBatch> batches,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        using var pending = BeginPending(subscriber, measurement.Subject, _onNextPartitions);
        var started = measurement.Start();
        ObserverPageResult result;
        try
        {
            var call = subscriber.OnNextPartitions(batches, context);
            try
            {
                result = timeout <= TimeSpan.Zero ? await call.WaitAsync(cancellationToken) : await call.WaitAsync(timeout, cancellationToken);
            }
            catch (TimeoutException) when (timeout > TimeSpan.Zero)
            {
                _ = call.ContinueWith(static abandoned => _ = abandoned.Exception, TaskScheduler.Default);
                pending.Abandon();
                throw new SubscriberCallTimedOut(timeout, pending.Subject);
            }
        }
        catch (Exception exception)
        {
            if (exception is TimeoutException transportTimeout) SubscriberTimeoutIdentity.Attach(transportTimeout, pending.Subject);
            measurement.Record(started, exception);
            throw;
        }

        measurement.Record(started, result, batches);
        return result;
    }

    static string GateKeyFor(IObserverSubscriber subscriber) =>
        subscriber is GrainReference reference
            ? reference.GrainId.ToString()
            : RuntimeHelpers.GetHashCode(subscriber).ToString(CultureInfo.InvariantCulture);

    static async Task<ObserverSubscriberResult> OnNextWithinOneCall(
        IObserverSubscriber subscriber,
        TimeSpan timeout,
        Key partition,
        IEnumerable<AppendedEvent> events,
        ObserverSubscriberContext context,
        SubscriberCallMeasurement measurement,
        CancellationToken cancellationToken)
    {
        if (subscriber is IWebhookObserverSubscriber webhook)
        {
            return await OnNextWebhook(webhook, new(timeout, TimeProvider.System), partition, events, context, cancellationToken, measurement);
        }

        var started = Stopwatch.GetTimestamp();
        using var pending = BeginPending(subscriber, measurement.Subject, _onNext);
        ObserverSubscriberResult result;
        try
        {
            var call = subscriber.OnNext(partition, events, context);
            result = await WaitForAnswer(call, timeout, partition, started, cancellationToken, pending);
        }
        catch (Exception exception)
        {
            if (exception is TimeoutException transportTimeout) SubscriberTimeoutIdentity.Attach(transportTimeout, pending.Subject);
            measurement.Record(started, exception);
            throw;
        }

        measurement.Record(started, result);
        return result;
    }
}
