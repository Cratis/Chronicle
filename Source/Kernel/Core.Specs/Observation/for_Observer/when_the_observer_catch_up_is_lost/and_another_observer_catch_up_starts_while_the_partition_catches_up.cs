// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// The other catch-up leaves the partition out, so it can not deliver a later event of it first (#7210).
/// </summary>
/// <remarks>
/// The jobs are substitutes, so no event is delivered here. The order is worked out from the start of each request and from the
/// partitions the observer leaves out, for a partition that also gets event 101, when the other catch-up runs first.
/// </remarks>
public class and_another_observer_catch_up_starts_while_the_partition_catches_up : given.a_partition_waiting_for_the_observer_catch_up
{
    static readonly EventSequenceNumber _latestEvent = 101UL;
    readonly List<EventSequenceNumber> _delivered = [];
    IEnumerable<Key> _leftOut = [];

    Task Establish() => DeliverLaterEventOfAnotherPartition();

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await _observer.CatchUp();

        var requests = _jobsManager.ReceivedCalls().SelectMany(_ => _.GetArguments()).ToArray();
        _leftOut = await _observer.GetFailedPartitionKeys();
        if (!_leftOut.Contains(_waitingPartition)) Deliver(requests.OfType<CatchUpObserverRequest>().Last().FromEventSequenceNumber);
        Deliver(requests.OfType<CatchUpObserverPartitionRequest>().Single(_ => _.Key == _waitingPartition).FromSequenceNumber);
    }

    [Fact] void should_leave_the_partition_out_of_the_other_catch_up() => _leftOut.ShouldContain(_waitingPartition);
    [Fact] void should_deliver_the_events_once_and_in_order() => _delivered.ShouldEqual([_waitingEvent, _latestEvent]);

    void Deliver(EventSequenceNumber from) => _delivered.AddRange(new[] { _waitingEvent, _latestEvent }.Where(_ => _ >= from));
}
