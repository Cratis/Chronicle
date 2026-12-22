// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using WithdrawalResult = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

public class with_a_registration_added_after_a_contribution : given.a_service_with_contribution_history
{
    EventStoreSubscriptionRevision? _revision;
    WithdrawalResult _result;

    async Task Establish()
    {
        CommitContribution();
        _revision = await AddWithRevision(_y);
    }

    async Task Because() => _result = await Withdraw(_revision);

    [Fact] void should_refuse_the_registration_withdrawal() => _result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Changed);
    [Fact] void should_not_offer_a_revision() => _result.Current.ShouldBeNull();
    [Fact] void should_not_append_any_facts() => _withdrawalEvents.ShouldBeEmpty();
    [Fact] async Task should_keep_the_other_owners_contribution() =>
        ((EventStoreSubscriptionLifecycle.Live)(await ReadHistory()).Lifecycle).Contributions[new(null, "owner-a")].ShouldContainOnly(_x);

    [Fact] async Task should_keep_delivering_the_contribution_and_registration() => (await CommittedTypes()).ShouldContainOnly(_x, _y);
}
