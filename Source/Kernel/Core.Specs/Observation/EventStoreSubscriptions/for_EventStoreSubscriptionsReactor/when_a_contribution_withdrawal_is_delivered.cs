// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor;

public class when_a_contribution_withdrawal_is_delivered : a_reactor_reconciling_durable_records
{
    readonly EventStoreSubscriptionContributionWithdrawn _withdrawal = new("owner", null);
    EventContext _context;

    async Task Establish()
    {
        Commit(new EventStoreSubscriptionContributed("owner", null, _definition.SourceEventStore, _definition.EventTypes));
        await _history.Store.Save(_definition);
        _context = Commit(_withdrawal);
    }

    Task Because() => _reactor.ContributionWithdrawn(_withdrawal, _context);

    [Fact] async Task should_remove_the_published_policy() =>
        (await _history.Store.Get(_definition.Identifier)).ShouldBeNull();
}
