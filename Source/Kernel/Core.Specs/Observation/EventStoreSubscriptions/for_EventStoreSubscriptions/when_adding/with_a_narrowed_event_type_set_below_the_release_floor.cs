// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Releases;
using Registration = Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_a_narrowed_event_type_set_below_the_release_floor : given.a_service_that_can_add
{
    bool _ready;

    protected override IClusterReleases ClusterReleases
    {
        get
        {
            var releases = Substitute.For<IClusterReleases>();
            releases.Summarize().Returns(new ClusterReleaseSummary([(new(19, 262, 0), 1), (new(19, 264, 0), 1)], 0, 0));
            return releases;
        }
    }

    async Task Establish()
    {
        var committed = new Registration("test-subscription-id", Source, [new EventType("kept-event-type", 1), new EventType("other-release-event-type", 1)]);
        _committed.Commit(committed);
        await Publish(committed);
        _subscriptionsManager.Add(Arg.Any<Registration>()).Returns(call => Publish(call.Arg<Registration>()));
    }

    async Task Because()
    {
        var response = await _service.AddWithRevisions(Request(Source, new Contracts.Events.EventType { Id = "kept-event-type", Generation = 1 }));
        _ready = response.Subscriptions.Single().Ready;
    }

    [Fact]
    void should_report_ready_when_only_the_published_types_are_established() => _ready.ShouldBeTrue();
}
