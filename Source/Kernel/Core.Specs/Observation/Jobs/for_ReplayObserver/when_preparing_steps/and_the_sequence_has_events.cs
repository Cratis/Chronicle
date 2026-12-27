// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_preparing_steps;

public class and_the_sequence_has_events : given.a_replay_observer_job
{
    EventSequenceNumber _tail = 5UL;
    IImmutableList<JobStepDetails> _steps;

    IEnumerable<HandleEventsForPartitionArguments> Arguments => _steps.Select(_ => (HandleEventsForPartitionArguments)_.Request);

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reducer };
        var sequence = Substitute.For<IEventSequenceStorage>();
        _namespaceStorage.GetEventSequence(_request.ObserverKey.EventSequenceId).Returns(sequence);
        sequence.GetTailSequenceNumber(
            Arg.Any<IEnumerable<EventType>>(),
            Arg.Any<EventSourceId>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamId>(),
            Arg.Any<EventStreamType>()).Returns(_ => Task.FromResult(_tail));

        // Events are appended once the partitions are being listed.
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ =>
        {
            _tail = 8UL;
            return CreateKeys((Key)"partition-1", (Key)"partition-2");
        });
    }

    async Task Because() => _steps = await _job.PrepareStepsForTesting(_request);

    [Fact] void should_read_through_the_end_from_before_the_partitions_were_listed() => Arguments.Select(_ => _.ReadsThrough).ShouldEqual([new EventSequenceNumber(5), new EventSequenceNumber(5)]);
    [Fact] void should_not_limit_the_partitions() => Arguments.All(_ => _.EndEventSequenceNumber == EventSequenceNumber.Max).ShouldBeTrue();
}
