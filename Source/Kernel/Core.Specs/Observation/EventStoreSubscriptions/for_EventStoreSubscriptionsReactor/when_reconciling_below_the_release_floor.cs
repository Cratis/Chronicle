// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.given;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor;

public class when_reconciling_below_the_release_floor : a_reactor_reconciling_durable_records
{
    protected override IClusterReleases ClusterReleases
    {
        get
        {
            var releases = Substitute.For<IClusterReleases>();
            releases.Summarize().Returns(MixedReleases);
            return releases;
        }
    }

    Task Establish()
    {
        _observersAreSubscribed = true;
        return _history.Store.Save(_definition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_published_subscription_when_a_contribution_changes(bool withdrawn)
    {
        var contributed = new EventStoreSubscriptionContributed("owner", null, _definition.SourceEventStore, [SecondEventType]);
        var context = Commit(contributed);
        if (withdrawn)
        {
            var withdrawal = new EventStoreSubscriptionContributionWithdrawn("owner", null);
            await _reactor.ContributionWithdrawn(withdrawal, Commit(withdrawal));
        }
        else
        {
            await _reactor.Contributed(contributed, context);
        }

        (await _history.Store.Get(_definition.Identifier))!.EventTypes.ShouldContainOnly(EventType);
        (await ObserverOf("Tenant1").GetSubscription()).IsSubscribed.ShouldBeTrue();
    }

    [Fact]
    async Task should_delete_the_row_and_unsubscribe_when_a_removal_is_delivered()
    {
        var removed = new EventStoreSubscriptionRemoved();
        var context = Commit(removed);
        _history.Commit(Definition(EventType, SecondEventType));

        await _reactor.Removed(removed, context);

        (await _history.Store.Get(_definition.Identifier)).ShouldBeNull();
        (await ObserverOf("Tenant1").GetSubscription()).IsSubscribed.ShouldBeFalse();
    }
}
