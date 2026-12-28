// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_activating;

public class below_the_release_floor : given.a_manager_reading_durable_records
{
    Task Because()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        return CreateManager(() =>
        {
            _history.Commit(Definition(EventType, SecondEventType));
            return _history.Store.Save(Definition());
        });
    }

    [Fact]
    async Task should_keep_the_published_event_types() =>
        (await _history.Store.Get(SubscriptionName))!.EventTypes.ShouldContainOnly(EventType);
}
