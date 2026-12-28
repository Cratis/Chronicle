// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;

public abstract class an_append_racing_a_policy_change : a_service_supporting_contributions
{
    protected void CommitThen(object laterFact) =>
        _eventSequence.AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(_ =>
            {
                var position = _committed.Commit(_id, new EventStoreSubscriptionContributed(Owner, null, Source, [_first]));
                _committed.Commit(_id, laterFact);
                return new AppendManyResult { ConcurrencyCheckPerformed = true, SequenceNumbers = [position] };
            });
}
