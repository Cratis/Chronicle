// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class an_identical_subscription_with_a_committed_proof : given.a_service_with_an_enforced_caller
{
    void Establish() => CommitSigned(5, SignedFor(_tail));

    async Task Because() => await _service.Add(_request);

    [Fact] async Task should_publish_the_proven_owner() =>
        (await _committed.Store.Get("subscription"))!.Creator.ShouldEqual(new EventStoreSubscriptionCreator(_caller.Issuer, _caller.Subject, _caller.IsClient));

    [Fact] void should_append_nothing() =>
        _eventSequence.DidNotReceive().AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
