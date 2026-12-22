// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using WithdrawalResult = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

public class with_a_contribution_withdrawn_after_a_registration : given.a_service_with_contribution_history
{
    EventStoreSubscriptionRevision? _revision;
    WithdrawalResult _result;

    async Task Establish()
    {
        CommitContribution();
        _revision = await AddWithRevision(_y);
        CommitContributionWithdrawal();
    }

    async Task Because() => _result = await Withdraw(_revision);

    [Fact] void should_refuse_the_stale_registration_revision() => _result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Changed);
    [Fact] void should_not_offer_the_contribution_withdrawal_revision() => _result.Current.ShouldBeNull();
    [Fact] void should_not_append_any_facts() => _withdrawalEvents.ShouldBeEmpty();
    [Fact] async Task should_not_restore_the_withdrawn_contribution() => (await CommittedTypes()).ShouldContainOnly(_y);
}
