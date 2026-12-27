// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_ObserverSubscription.when_getting_the_subscriber_key;

public class and_the_projection_collapses_event_sources : given.a_subscription
{
    static readonly SiloAddress _otherSiloAddress = SiloAddress.FromParsableString("127.0.0.1:11112@2");
    ObserverSubscriberKey _first;
    ObserverSubscriberKey _afterSubscribingFromAnotherServer;

    void Because()
    {
        var subscription = SubscriptionFor(typeof(ICollapsingProjectionObserverSubscriber));
        _first = subscription.GetSubscriberKeyFor(partitions[0], silo_address);
        _afterSubscribingFromAnotherServer = (subscription with { SiloAddress = _otherSiloAddress }).GetSubscriberKeyFor(partitions[0], _otherSiloAddress);
    }

    [Fact] void should_reach_the_same_activation_whichever_server_subscribed() => _afterSubscribingFromAnotherServer.ShouldEqual(_first);
}
