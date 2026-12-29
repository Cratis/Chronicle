// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// A real observer together with the job steps and retry jobs that report to it, all reading the same event sequence.
/// </summary>
public class an_observer_with_its_jobs : an_observer_with_subscription
{
    protected static readonly Key partition = "some-partition";
    protected static readonly Key other_partition = "other-partition";

    protected an_in_memory_event_sequence _events;
    protected List<EventSequenceNumber> _retryStarts = [];
    protected List<EventSequenceNumber> _receivedByBrokenClient = [];
    protected List<EventSequenceNumber> _receivedByHealthyClient = [];
    protected Func<EventSequenceNumber[], ObserverSubscriberResult>? _brokenAnswer;

    CatchUpObserverRequest? _lastCatchUp;
    List<IncompletePartition>? _incompletePartitions;

    void Establish()
    {
        // The observer asks the grain factory for the subscriber by type, and its silo only knows the probe's type.
        subscription = subscription with { SubscriberType = typeof(IObserverSubscriber) };
        _observer.SetSubscription(subscription);

        _events = new();
        _events.Serve(_eventSequenceStorage);
        ReadEventRanges();
        _eventSequence.GetTailSequenceNumber().Returns(_ => Task.FromResult(_events.Tail));
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(call => Task.FromResult<Result<EventSequenceNumber, EventSequences.GetSequenceNumberError>>(_events.NextFrom(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSourceId?>(2))));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _jobStorage.Read<JobStateWithLastHandledEvent>(Arg.Any<JobId>()).Returns(_ =>
            Catch<JobStateWithLastHandledEvent, Cratis.Choreography.Storage.Jobs.JobError>.Success(new() { Request = _lastCatchUp, IncompletePartitions = _incompletePartitions }));
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var numbers = call.ArgAt<IEnumerable<AppendedEvent>>(1).Select(_ => _.Context.SequenceNumber).ToArray();
                if (_brokenAnswer is not null)
                {
                    _receivedByBrokenClient.AddRange(numbers);
                    return Task.FromResult(_brokenAnswer(numbers));
                }

                _receivedByHealthyClient.AddRange(numbers);
                return Task.FromResult(ObserverSubscriberResult.Ok(numbers[^1]));
            });
    }

    /// <summary>
    /// The client answers that it failed, while claiming the last event it was given as handled.
    /// </summary>
    protected void ClientFailsAfterReportingTheLastEvent() =>
        _brokenAnswer = numbers => new(ObserverSubscriberState.Failed, numbers[^1], ["boom"], "stack");

    protected void ClientFailsReportingNothingHandled() =>
        _brokenAnswer = _ => new(ObserverSubscriberState.Failed, EventSequenceNumber.Unavailable, ["boom"], "stack");

    protected void ClientIsHealthy() => _brokenAnswer = null;

    protected bool IsFailed(Key key) => _failedPartitionsState.IsFailed(key);

    protected void ObserverHasMovedTo(ulong next) => _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = next };

    /// <summary>
    /// An ordinary failure at the first event, leaving the partition waiting for a retry.
    /// </summary>
    /// <param name="sequenceNumber">The event the partition failed at.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task PartitionHasFailedAt(ulong sequenceNumber)
    {
        ObserverHasMovedTo(_events.Tail.Value + 1);
        await _observer.PartitionFailed(partition, sequenceNumber, ["earlier failure"], string.Empty, Concepts.Observation.FailureKind.Handling);
    }

    /// <summary>
    /// A catch-up over all partitions in one walk, concluded the way the catch-up job concludes it.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidOperationException">The sweep never reached the client.</exception>
    protected async Task CatchUpInOneSweep()
    {
        var sweep = new a_sweep_step_run();
        await sweep.InitializeAsync();

        // The sweep asks the grain factory for the subscriber by type, and its silo only knows the probe's type.
        _observer.SetSubscription(subscription with { SubscriberType = typeof(Jobs.for_HandleEventsForObserver.given.ISomeObserverType) });
        var result = await sweep.Run(_observer, subscription, _events, _subscriber);
        _observer.SetSubscription(subscription);
        if (_receivedByBrokenClient.Count == 0)
        {
            throw new InvalidOperationException($"The sweep never reached the client: {(result.TryGetError(out var failed) ? string.Join(' ', failed.ErrorMessages) : "no error")}");
        }
        var job = new JobStateWithLastHandledEvent();
        job.HandleResult(result, new System.Text.Json.JsonSerializerOptions());
        await _observer.CaughtUp(JobId.New(), job.LastHandledEventSequenceNumber, EventSequenceNumber.Unavailable);
    }

    protected void ReadEventRanges(Func<Task>? beforeReading = null) =>
        _eventSequenceStorage.Configure().GetRange(
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSequenceNumber>(),
            Arg.Any<EventSourceId?>(),
            Arg.Any<IEnumerable<EventType>?>(),
            Arg.Any<IEnumerable<Tag>?>(),
            Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                if (beforeReading is not null) await beforeReading();
                return (IEventCursor)new an_event_cursor_that_reads_once(
                    _events.Between(call.ArgAt<EventSequenceNumber>(0), call.ArgAt<EventSequenceNumber>(1), call.ArgAt<EventSourceId?>(2)), null);
            });

    protected void AllowReplay()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }

    protected Task Resubscribe() =>
        _observer.Subscribe<IObserverSubscriber>(_definitionStorage.State.Type, [EventType.Unknown], SiloAddress.Zero);

    protected async Task Retry(Func<Exception>? failureAfterReading = null, int attempts = 1, Action? beforeReading = null, Func<Task>? afterLastLookup = null, JobStepResult? reportedResult = null, Key? key = null, Func<Task>? beforeReporting = null)
    {
        _jobsManager.ClearReceivedCalls();
        await _observer.TryStartRecoverJobForFailedPartition(key ?? partition);
        var request = StartedRequests<RetryFailedPartitionRequest>().Single();
        _retryStarts.Add(request.FromSequenceNumber);
        beforeReading?.Invoke();
        var step = reportedResult ?? await RunPartitionStep(
            new(request.ObserverKey, request.ObserverType, request.Key, request.FromSequenceNumber, request.ReplayUpTo ?? EventSequenceNumber.Max, EventObservationState.None, request.EventTypes)
            {
                ReaderScope = request.ReaderScope,
                EpisodeId = request.EpisodeId,
                DeferralId = request.DeferralId,
                ReplayEpoch = request.ReplayEpoch,
                RecoveryToken = request.RecoveryToken
            },
            failureAfterReading,
            attempts);
        if (beforeReporting is not null) await beforeReporting();
        var job = new a_retry_job_run();
        await job.InitializeAsync();
        await job.Complete(_observer, _events, request, step, afterLastLookup);
    }

    protected async Task<JobStepResult> RunPartitionStep(HandleEventsForPartitionArguments arguments, Func<Exception>? failureAfterReading = null, int attempts = 1)
    {
        var step = new a_partition_step_run();
        await step.InitializeAsync();
        var result = await step.Run(_observer, subscription, _subscriber, _events, arguments, failureAfterReading, attempts);
        var request = StartedRequests<CatchUpObserverRequest>().LastOrDefault();
        if (request is not null && arguments.StartEventSequenceNumber == request.FromEventSequenceNumber)
        {
            if (!ReferenceEquals(_lastCatchUp, request))
            {
                _lastCatchUp = request;
                _incompletePartitions = [];
            }
            if (result.TryGetError(out _))
            {
                var lastHandled = HandleEventsStepResults.ReadProgress(result, new JsonSerializerOptions())?.LastHandledEventSequenceNumber;
                _incompletePartitions!.Add(new(arguments.Partition, lastHandled ?? EventSequenceNumber.Unavailable, arguments.StartEventSequenceNumber));
            }
        }
        return result;
    }

    /// <summary>
    /// Appends an event, offers it to the observer the way live delivery does and runs every job that makes it start.
    /// </summary>
    /// <param name="sequenceNumber">The position of the event.</param>
    /// <param name="key">The partition of the event.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task AppendAndDeliver(ulong sequenceNumber, Key key)
    {
        _jobsManager.ClearReceivedCalls();
        var appended = _events.Append(sequenceNumber, key.Value.ToString()!);
        await _observer.Handle(key, [appended]);
        FixtureMustNotFail(key);
        await RunStartedCatchUps();
    }

    /// <summary>
    /// A healthy client answers every delivery, so a failure recorded while it is in place comes from the fixture and not from what is specified.
    /// </summary>
    /// <param name="key">The partition that must not have failed.</param>
    /// <exception cref="InvalidOperationException">Delivery to the healthy client failed.</exception>
    void FixtureMustNotFail(Key key)
    {
        var attempt = _brokenAnswer is null ? _failedPartitionsState.Partitions.FirstOrDefault(_ => _.Partition == key)?.Attempts.LastOrDefault() : null;
        if (attempt is not null)
        {
            throw new InvalidOperationException($"Delivery to the healthy client failed at {attempt.SequenceNumber}: {string.Join(' ', attempt.Messages)} {attempt.StackTrace}");
        }
    }

    protected T[] StartedRequests<T>() => _jobsManager.ReceivedCalls()
        .SelectMany(call => call.GetArguments())
        .OfType<T>()
        .ToArray();

    protected async Task RunStartedCatchUps()
    {
        foreach (var request in StartedRequests<CatchUpObserverPartitionRequest>())
        {
            await RunPartitionStep(new(request.ObserverKey, request.ObserverType, request.Key, request.FromSequenceNumber, EventSequenceNumber.Max, EventObservationState.None, request.EventTypes));
        }

        foreach (var request in StartedRequests<CatchUpObserverRequest>())
        {
            foreach (var key in _events.Between(request.FromEventSequenceNumber, EventSequenceNumber.Max, null).Select(_ => _.Context.EventSourceId).Distinct())
            {
                await RunPartitionStep(new(request.ObserverKey, request.ObserverType, key.Value, request.FromEventSequenceNumber, EventSequenceNumber.Max, EventObservationState.None, request.EventTypes));
            }
        }
    }
}
