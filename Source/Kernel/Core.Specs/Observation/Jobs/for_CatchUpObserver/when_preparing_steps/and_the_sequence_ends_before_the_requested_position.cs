// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_preparing_steps;

/// <summary>
/// A step can not end before it starts.
/// </summary>
public class and_the_sequence_ends_before_the_requested_position : given.a_catch_up_observer_job
{
    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reactor, FromEventSequenceNumber = 10UL };
        _lastEvent = 9UL;
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(CreateKeys((Key)"partition"));
    }

    async Task Because() => await StartAndLetTheStepsCome();

    [Fact] void should_not_prepare_any_steps() => _job.PreparedSteps!.ShouldBeEmpty();
    [Fact] void should_not_hold_any_partition() =>
        _observer.Received(1).RegisterCatchingUpPartitions(Arg.Any<JobId>(), Arg.Any<ulong?>(), Arg.Is<IEnumerable<Key>>(_ => !_.Any()), false, true);
}
