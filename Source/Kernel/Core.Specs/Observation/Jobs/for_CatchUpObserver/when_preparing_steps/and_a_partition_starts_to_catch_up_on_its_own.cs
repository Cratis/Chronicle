// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_preparing_steps;

/// <summary>
/// The partition gets its own catch-up after the keys were chosen, but before the observer knows which ones this job delivers to.
/// </summary>
public class and_a_partition_starts_to_catch_up_on_its_own : given.a_catch_up_observer_job
{
    static readonly Key _partition = (Key)"partition-1";
    static readonly Key _partitionOnItsOwn = (Key)"partition-2";
    bool _registered;

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reactor };
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(CreateKeys(_partition, _partitionOnItsOwn));
        _observer.GetFailedPartitionKeys().Returns(_ => Task.FromResult<IEnumerable<Key>>(_registered ? [_partitionOnItsOwn] : []));
        _observer.When(_ => _.RegisterCatchingUpPartitions(Arg.Any<JobId>(), Arg.Any<ulong?>(), Arg.Any<IEnumerable<Key>>(), Arg.Any<bool>(), Arg.Any<bool>()))
            .Do(_ => _registered = true);
    }

    Task Because() => StartAndLetTheStepsCome();

    [Fact] void should_only_prepare_a_step_for_the_other_partition() => _job.PreparedSteps!.Select(_ => _.Request)
        .OfType<HandleEventsForPartitionArguments>().Select(_ => _.Partition).ShouldContainOnly([_partition]);
}
