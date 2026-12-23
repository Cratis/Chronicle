// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The gap is left to a catch-up, which can only be asked for once the observer is activated: its job asks the observer whether it
/// is subscribed, and an activation that waited for the job would wait for itself.
/// </summary>
public class when_the_gap_is_larger_than_the_bound : given.a_dormant_client_observer
{
    int _catchUpsWhileActivating;

    protected override int ResumeMaxEvents => 3;

    void Establish() => Append(Enumerable.Range(0, 5).Select(index => EventAt((ulong)index)).ToArray());

    async Task Because()
    {
        await Wake();
        _catchUpsWhileActivating = CatchUpsStarted;
        await FinishWake();
    }

    [Fact] void should_not_deliver_inside_the_activation() => _delivered.Count.ShouldEqual(0);
    [Fact] void should_not_ask_for_a_catch_up_inside_the_activation() => _catchUpsWhileActivating.ShouldEqual(0);
    [Fact] void should_fall_back_to_the_catch_up_path_once() => CatchUpsStarted.ShouldEqual(1);
    [Fact] void should_keep_the_cursor_where_it_was() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(0UL);
}
