// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_the_server_stops_before_the_failure_is_stored : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "Something";

    readonly given.failing_storage<FailedPartitions> _failures = new();

    protected override void ConfigureProbes(TestKitSilo silo) =>
        silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    async Task Establish()
    {
        _subscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ =>
            {
                // The cursor advanced during delivery, so ordinary catch-up would miss event 42.
                _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 43UL, LastHandledEventSequenceNumber = 41UL };
                return ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable);
            });
        _jobsManager
            .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

        _failures.FailWrites = true;
        await _observer.Handle(Partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);
    }

    async Task Because()
    {
        // The failure never reached storage.
        _failures.State = new();
        _failures.FailWrites = false;
        await Crash();
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero);
    }

    [Fact] void should_retry_the_failed_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(
            Arg.Is<CatchUpObserverPartitionRequest>(_ => _.Key == (Key)Partition && _.FromSequenceNumber <= (EventSequenceNumber)42UL));
}
