// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_first_positioned;

public class and_the_state_save_fails : given.a_new_client_observer
{
    readonly InvalidOperationException _failure = new("Storage unavailable");
    Exception? _error;

    void Establish()
    {
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromResult<EventSequenceNumber>(100UL));
        _snapshots.BeforeWrite = () => Task.FromException(_failure);
    }

    async Task Because() => _error = await Catch.Exception(() => Subscribe());

    [Fact] void should_surface_the_save_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_not_report_initial_positioning() => FirstPositions.ShouldBeEmpty();
    [Fact] void should_not_count_initial_positioning() => _measurements.SumOf(Counter).ShouldEqual(0);
}
