// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_the_first_partition_fails : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish()
    {
        _log.AddRange([EventAt(11, "first"), EventAt(12, "second")]);
        _reactor.OnNext((Key)"first", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "failed"));
    }

    async Task Because()
    {
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_not_dispatch_a_later_partition() => _delivered.ShouldBeEmpty();
    [Fact] void should_preserve_the_failed_position_for_recovery() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(11UL);
}
