// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;
using Orleans.Utilities;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_completed_with_failures;

public class and_the_subscriber_returns_an_unknown_answer : for_HandleEventsForPartition.given.a_client_without_page_delivery
{
    readonly TestKitSilo _retrySilo = new();
    TestableRetryFailedPartition _retry;
    readonly JsonSerializerOptions _serializerOptions = new();
    EventSequenceNumber _failedAt = EventSequenceNumber.Unavailable;

    async Task Establish()
    {
        _performState.EventObservationState = EventObservationState.None;
        _performState.StartEventSequenceNumber = 10UL;
        var first = EventOfSize(10);
        var second = EventOfSize(20);
        AppendedEvent[] events =
        [
            first with { Context = first.Context with { Tags = [new("audited")] } },
            second with { Context = second.Context with { Tags = [new("audited")] } },
            EventOfSize(30)
        ];
        Deliver(typeof(IReactorObserverSubscriber), events);
        var subscription = await _observer.GetSubscription();
        _observer.GetSubscription().Returns(subscription with { Filters = new(["audited"]) });
        _answer = (batch, call) => Task.FromResult(call == 1
            ? new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty)
            : ObserverSubscriberResult.Ok(batch[^1]));
        _observer.When(observer => observer.PartitionFailed(_performState.Partition, Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling))
            .Do(call => _failedAt = call.ArgAt<EventSequenceNumber>(1));

        var namespaceStorage = _storage.GetEventStore(_performState.ObserverKey.EventStore).GetNamespace(_performState.ObserverKey.Namespace);
        namespaceStorage.Jobs.Returns(Substitute.For<IJobStorage>());
        var stepStorage = Substitute.For<IJobStepStorage>();
        namespaceStorage.JobSteps.Returns(stepStorage);
        stepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>())
            .Returns(Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty)));

        var eventStorage = namespaceStorage.GetEventSequence(_performState.ObserverKey.EventSequenceId);
        eventStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<IEnumerable<Tag>?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var start = call.ArgAt<EventSequenceNumber>(0);
                var cursor = Substitute.For<IEventCursor>();
                cursor.Current.Returns(events.Where(@event => @event.Context.SequenceNumber >= start).ToArray());
                cursor.MoveNext().Returns(Task.FromResult(true), Task.FromResult(false));
                return Task.FromResult(cursor);
            });

        var jobTypes = Substitute.For<IJobTypes>();
        jobTypes.GetFor(Arg.Any<Type>()).Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType("RetryFailedPartition")));

        // A test silo creates one grain only, and the job step already has one.
        _retrySilo.AddProbe(_ => _observer);
        _retrySilo.AddService(_storage);
        _retrySilo.AddService(jobTypes);
        _retrySilo.AddService(_serializerOptions);
        _retrySilo.AddService(NullLogger<IJob>.Instance);
        _retrySilo.AddService(NullLogger<ObserverManager<IJobObserver>>.Instance);
        _retrySilo.AddService<ILoggerFactory>(NullLoggerFactory.Instance);
        _retry = await _retrySilo.CreateGrainAsync<TestableRetryFailedPartition>(JobId.New(), new JobKey("event-store", "event-store-namespace"));
    }

    async Task Because()
    {
        var performed = await _jobStep.InvokePerformStep(_performState);
        performed.TryGetResult(out var stepResult).ShouldBeTrue();
        var storage = _retrySilo.StorageManager.GetStorage<JobStateWithLastHandledEvent>(typeof(TestableRetryFailedPartition).FullName);
        storage.State.HandleResult(stepResult, _serializerOptions);
        await _retry.Start(new(_performState.ObserverKey, ObserverType.Reactor, _performState.Partition, _performState.StartEventSequenceNumber, []));

        if (_failedAt.IsActualValue)
        {
            _performState.StartEventSequenceNumber = _failedAt;
            await _jobStep.InvokePerformStep(_performState);
        }
    }

    [Fact] Task should_record_one_failed_attempt_at_the_first_matching_event() => _observer.Received(1).PartitionFailed(
        _performState.Partition, new(10), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);

    [Fact] Task should_not_clear_the_failure() => _observer.DidNotReceiveWithAnyArgs().FailedPartitionRecovered(default!, default!, default!);
    [Fact] Task should_not_report_partial_recovery() => _observer.DidNotReceive().FailedPartitionPartiallyRecovered(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>());
    [Fact] void should_deliver_both_matching_events_again_from_the_reported_position() => CallsAsText().ShouldEqual("10,20|10,20");
}
