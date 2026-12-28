// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_the_stamp_of_a_filtered_record_matches : given.a_dormant_filtered_client_observer
{
    async Task Because()
    {
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeTrue();
    [Fact] void should_move_past_what_the_filter_excludes() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(105UL);
}
