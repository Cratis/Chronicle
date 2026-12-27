// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_preparing_steps;

/// <summary>
/// The steps finish at different times, so they must all end at an event that was there before any partition was listed.
/// </summary>
public class and_events_are_appended_while_the_partitions_are_listed : given.a_catch_up_observer_job
{
    static readonly Key _key1 = (Key)"partition-1";
    static readonly Key _key2 = (Key)"partition-2";

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reactor };
        _lastEvent = 9UL;
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ =>
        {
            _lastEvent = 12UL;
            return CreateKeys(_key1, _key2);
        });
    }

    async Task Because() => await StartAndLetTheStepsCome();

    [Fact] void should_prepare_a_step_per_partition() => _job.PreparedSteps!.Count.ShouldEqual(2);
    [Fact] void should_end_every_step_at_the_event_that_was_last_before_the_listing() =>
        _job.PreparedSteps!.All(step => ((HandleEventsForPartitionArguments)step.Request).EndEventSequenceNumber == 9UL).ShouldBeTrue();
}
