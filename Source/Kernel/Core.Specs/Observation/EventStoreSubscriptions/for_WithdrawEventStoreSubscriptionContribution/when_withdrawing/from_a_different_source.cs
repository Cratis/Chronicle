// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_WithdrawEventStoreSubscriptionContribution.when_withdrawing;

public class from_a_different_source : a_service_supporting_contributions
{
    void Establish() => _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, "other", [_first]));

    async Task Because() => _outcome = await Withdraw(Source, Target);

    [Fact] void should_refuse_an_identifier_in_use_by_a_different_source() => _outcome.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
    [Fact] Task should_not_append_a_withdrawal() => _eventSequence.DidNotReceive().AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
