// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor;

public class when_a_contribution_is_delivered : a_reactor_reconciling_durable_records
{
    EventStoreSubscriptionContributed _contribution;
    EventContext _context;

    void Establish()
    {
        _contribution = new("owner", null, _definition.SourceEventStore, _definition.EventTypes);
        _context = Commit(_contribution);
    }

    Task Because() => _reactor.Contributed(_contribution, _context);

    [Fact] async Task should_publish_the_committed_policy() =>
        EventStoreSubscriptionCoverage.Matches(await _history.Store.Get(_definition.Identifier), _definition).ShouldBeTrue();
}
