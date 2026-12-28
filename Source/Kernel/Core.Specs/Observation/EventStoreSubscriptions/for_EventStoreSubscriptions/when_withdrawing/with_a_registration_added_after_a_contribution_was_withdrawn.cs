// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using WithdrawalResult = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

public class with_a_registration_added_after_a_contribution_was_withdrawn : given.a_service_with_contribution_history
{
    EventStoreSubscriptionRevision? _revision;
    WithdrawalResult _result;

    async Task Establish()
    {
        CommitContribution();
        CommitContributionWithdrawal();
        _revision = await AddWithRevision(_y);
    }

    async Task Because() => _result = await Withdraw(_revision);

    [Fact] void should_withdraw_the_registration() => _result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Withdrawn);
    [Fact] void should_only_append_a_removal() => _withdrawalEvents.Select(fact => fact.GetType()).ShouldEqual([typeof(EventStoreSubscriptionRemoved)]);
    [Fact] async Task should_not_restore_the_withdrawn_contribution() => (await ReadHistory()).Definition.ShouldBeNull();
}
