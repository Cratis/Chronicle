// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.given;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor;

[PerFactSpecificationLifecycle]
public class when_a_contribution_fact_is_delivered : a_manager_reading_durable_records
{
    EventStoreSubscriptionsReactor _reactor;

    async Task Establish()
    {
        await CreateManager();
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IEventStoreSubscriptionsManager>("Target", null).Returns(_manager);
        _reactor = new(grains, Substitute.For<IStorage>(), NullLogger<EventStoreSubscriptionsReactor>.Instance, Options.Create(new ChronicleOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_publish_the_committed_policy_without_a_command_reconciling_it(bool withdrawn)
    {
        var definition = Definition();
        var contribution = new EventStoreSubscriptionContributed("owner", null, definition.SourceEventStore, definition.EventTypes);
        var position = _history.Commit(definition.Identifier, contribution);
        var context = EventContext.Empty with { EventStore = "Target", EventSourceId = definition.Identifier.Value };
        if (withdrawn)
        {
            await _history.Store.Save(definition);
            var withdrawal = new EventStoreSubscriptionContributionWithdrawn("owner", null);
            position = _history.Commit(definition.Identifier, withdrawal);
            await _reactor.ContributionWithdrawn(withdrawal, context with { SequenceNumber = position });
        }
        else
        {
            await _reactor.Contributed(contribution, context with { SequenceNumber = position });
        }

        var published = await _history.Store.Get(definition.Identifier);
        EventStoreSubscriptionCoverage.Matches(published, withdrawn ? null : definition).ShouldBeTrue();
    }
}
