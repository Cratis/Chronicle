// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using WithdrawalResult = Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions.EventStoreSubscriptionWithdrawal;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_withdrawing;

public class with_an_earlier_empty_registration : given.a_service_with_contribution_history
{
    EventStoreSubscriptionRevision? _revision;
    WithdrawalResult _result;

    async Task Establish()
    {
        await AddWithRevision();
        _revision = await AddWithRevision(_y);
    }

    async Task Because() => _result = await Withdraw(_revision);

    [Fact] void should_withdraw_the_registration() => _result.Outcome.ShouldEqual(EventStoreSubscriptionWithdrawalOutcome.Withdrawn);
    [Fact] void should_restore_the_preceding_registration_without_types() => _withdrawalEvents.OfType<EventStoreSubscriptionAdded>().Single().EventTypes.ShouldBeEmpty();
    [Fact] async Task should_leave_an_empty_registration_live() => (await ReadHistory()).Definition!.EventTypes.ShouldBeEmpty();
}
