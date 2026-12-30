// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;
using NSubstitute.Extensions;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_retrying_a_walk_after_a_partition_fails : given.a_partition_page_job_step
{
    Catch<JobStepResult> _firstAttempt;

    [Fact]
    public void should_return_a_transient_failure_from_the_first_attempt()
    {
        _firstAttempt.TryGetResult(out var result).ShouldBeTrue();
        TransientTimeouts.TryGetTransientFailure(result, new JsonSerializerOptions(), out _).ShouldBeTrue();
    }

    [Fact]
    public void should_resume_after_the_acknowledged_event() => _startSequenceNumber.ShouldEqual((EventSequenceNumber)7UL);

    [Fact]
    public void should_deliver_only_the_healthy_partition_on_retry() =>
        _pages.SelectMany(page => page).SelectMany(batch => batch.Events).Select(@event => @event.Context.SequenceNumber.Value).ShouldEqual([10UL]);

    async Task Establish()
    {
        var jobId = JobId.New();
        _performState.Id = new(jobId, JobStepId.New());
        _performState.EventObservationState = EventObservationState.None;
        _performState.SkipFailedPartitions = true;
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(
            Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(new() { Id = jobId, IncompletePartitions = [] }));

        var failed = false;
        _observer.GetFailedPartitionKeys().Returns(_ => Task.FromResult<IEnumerable<Key>>(failed ? [(Key)"A"] : []));
        _observer.When(_ => _.PartitionFailed((Key)"A", (EventSequenceNumber)5UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling))
            .Do(_ => failed = true);

        AppendedEvent[] laterPage = [CreateEvent(9UL, "A"), CreateEvent(10UL, "B")];
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns([CreateEvent(5UL, "A"), CreateEvent(6UL, "B")], laterPage);
        _pageSubscriber.Configure().OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(
                _ => Task.FromResult(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
                {
                    [(Key)"A"] = ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Subscriber failure"),
                    [(Key)"B"] = ObserverSubscriberResult.Ok(6UL)
                })),
                _ => Task.FromException<ObserverPageResult>(new TimeoutException()));
        _firstAttempt = await _jobStep.InvokePerformStep(_performState);

        _eventCursor.MoveNext().Returns(true, false);
        _eventCursor.Current.Returns(laterPage);
        _pageSubscriber.Configure().OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var batches = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                _pages.Add(batches);
                return new ObserverPageResult(batches.ToDictionary(_ => _.Partition, _ => ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_stateStorage.State);
}
