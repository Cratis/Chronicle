// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;
using Cratis.Chronicle.Storage.EventSequences;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

public class and_a_hold_arrives_while_its_results_are_read : given.a_failing_partition_during_a_catch_up_walk
{
    bool _held;

    async Task Establish()
    {
        await StartWalk(walkingEveryPartition: false);
        Append(9UL, Partition);
        Append(12UL, "other");
        _eventSequenceStorage.Configure()
            .GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), null, Arg.Any<IEnumerable<EventType>>(), null, Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var from = call.ArgAt<EventSequenceNumber>(0);
                var through = call.ArgAt<EventSequenceNumber>(1);
                if (!_held)
                {
                    var (job, request) = _walks[0];
                    _held = await _observer.RegisterCatchingUpPartitions(job, request.OwnershipEpoch, [(Key)Partition], false, preparingSteps: true);
                }

                return (IEventCursor)new ListEventCursor(
                    _log.Where(_ => _.Context.SequenceNumber >= from && _.Context.SequenceNumber <= through).ToArray());
            });
        await RetrySucceeds();
    }

    Task Because() => ConcludeWalk();

    [Fact] void should_have_taken_the_hold_during_the_read() => _held.ShouldBeTrue();
    [Fact] void should_continue_after_the_events_the_retry_handled() =>
        _partitionCatchUps.Where(_ => _.Key == (Key)Partition).Select(_ => _.FromSequenceNumber).ShouldContainOnly((EventSequenceNumber)8UL);
}
