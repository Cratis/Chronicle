// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_WithdrawEventStoreSubscriptionContribution.when_withdrawing;

public class with_a_source_that_changes_on_retry : a_service_supporting_contributions
{
    void Establish()
    {
        var position = _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, Source, [_first]));
        _eventSequence.AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(_ =>
            {
                _committed.Commit(_id, new EventStoreSubscriptionRemoved());
                var replacement = _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, "other", [_first]));
                return new AppendManyResult { ConcurrencyViolations = [new(_id.Value, position, replacement)] };
            });
    }

    async Task Because() => _outcome = await Withdraw(Source, Target);

    [Fact] void should_refuse_the_source_of_the_replacement() => _outcome.Refusal.ShouldEqual(EventStoreSubscriptionContributionRefusal.IdentifierInUse);
    [Fact] Task should_not_retry_the_append_against_the_replacement() => _eventSequence.Received(1).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
