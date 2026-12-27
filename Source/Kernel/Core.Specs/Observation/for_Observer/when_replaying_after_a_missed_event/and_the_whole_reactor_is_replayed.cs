// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_after_a_missed_event;

public class and_the_whole_reactor_is_replayed : given.a_reactor_that_missed_an_event
{
    HandleEventsForPartitionArguments _step;
    EventSequenceNumber _lastEvent;

    async Task Because()
    {
        _jobsManager.ClearReceivedCalls();
        await _observer.Replay();
        var job = new given.a_replay_job_run();
        await job.InitializeAsync();
        _lastEvent = job.LastEvent;
        _step = await job.PrepareFor(StartedRequests<ReplayObserverRequest>().Single(), partition);
        await RunPartitionStep(_step);
    }

    [Fact] void should_replay_a_reactor() => _step.ObserverType.ShouldEqual(ObserverType.Reactor);
    [Fact] void should_read_from_the_start() => _step.StartEventSequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_read_to_the_event_that_was_last_when_the_replay_started() => _step.EndEventSequenceNumber.ShouldEqual(_lastEvent);
    [Fact] void should_not_have_delivered_the_event_before_the_replay() => _deliveredBeforeTheReplay.ShouldBeFalse();
    [Fact] void should_not_have_a_failed_partition_before_the_replay() => _failedBeforeTheReplay.ShouldBeFalse();
    [Fact] void should_deliver_the_missed_event() => _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(44));
}
