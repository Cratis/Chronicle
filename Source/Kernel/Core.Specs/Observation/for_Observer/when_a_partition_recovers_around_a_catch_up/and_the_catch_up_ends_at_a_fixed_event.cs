// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// The catch-up of the recovered partition reports before the catch-up of the observer concludes.
/// </summary>
public class and_the_catch_up_ends_at_a_fixed_event : given.a_catch_up_that_ends_at_a_fixed_event
{
    async Task Because()
    {
        await RunThePartitionsOwnCatchUp();
        await Conclude();
        await LetTheObserverSettle();
    }

    [Fact] void should_end_the_catch_up_before_the_later_event() => _receivedByCatchUp.ShouldContainOnly([_lastOfTheCatchUp]);
    [Fact] void should_deliver_the_skipped_event_once() => TimesReceived(_skipped).ShouldEqual(1);
    [Fact] void should_deliver_the_later_event_once() => TimesReceived(_afterTheEnd).ShouldEqual(1);
}
