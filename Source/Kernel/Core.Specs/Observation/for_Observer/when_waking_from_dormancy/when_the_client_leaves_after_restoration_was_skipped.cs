// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_the_client_leaves_after_restoration_was_skipped : given.a_dormant_client_observer
{
    ObserverDurableSubscription? _recordBeforeDeparture;

    protected override bool FloorIsReachedWhenWaking => false;

    async Task Because()
    {
        await Wake();
        _recordBeforeDeparture = Recorded;
        await _observer.UnsubscribeIfMatchesClient(_client.ConnectionId);
    }

    [Fact] void should_keep_the_record_until_the_client_leaves() => _recordBeforeDeparture.ShouldNotBeNull();
    [Fact] void should_forget_the_stored_subscription() => Recorded.ShouldBeNull();
}
