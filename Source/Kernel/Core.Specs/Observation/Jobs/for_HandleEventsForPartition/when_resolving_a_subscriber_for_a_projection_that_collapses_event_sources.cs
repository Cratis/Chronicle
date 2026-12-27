// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reflection;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition;

public class when_resolving_a_subscriber_for_a_projection_that_collapses_event_sources : given.a_performing_job_step
{
    static readonly SiloAddress _first = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    static readonly SiloAddress _second = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2);
    ObserverSubscription _subscriptionTheJobStepHolds;
    ObserverSubscription _subscriptionFromAnotherServer;
    ObserverSubscriberKey _result;

    void Establish()
    {
        _subscriptionTheJobStepHolds = new(
            "observer-id",
            new ObserverKey("observer-id", "event-store", "event-store-namespace", EventSequenceId.Log),
            [],
            typeof(ICollapsingProjectionObserverSubscriber),
            _first);
        _subscriptionFromAnotherServer = _subscriptionTheJobStepHolds with { SiloAddress = _second };
    }

    void Because() => _result = (ObserverSubscriberKey)typeof(HandleEventsForPartition)
        .GetMethod("GetObserverSubscriberKey", BindingFlags.Instance | BindingFlags.NonPublic)
        .Invoke(_jobStep, [_subscriptionTheJobStepHolds, (Key)"some-partition"]);

    [Fact] void should_use_the_same_activation_as_live_delivery_after_another_server_subscribed() =>
        _result.ShouldEqual(_subscriptionFromAnotherServer.GetSubscriberKeyFor("another-partition", _second));
}
