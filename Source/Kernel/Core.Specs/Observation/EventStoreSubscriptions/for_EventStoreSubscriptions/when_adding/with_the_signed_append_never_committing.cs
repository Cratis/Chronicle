// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_the_signed_append_never_committing : given.a_service_with_an_enforced_caller
{
    Exception _first;
    Exception _retry;

    void Establish()
    {
        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(new AppendManyResult { ConcurrencyCheckPerformed = true, ConcurrencyViolations = [new ConcurrencyViolation("subscription", 3, 4)] });

        // The manager remembers reservations like the real one, so a retry is judged against what was left behind.
        var reserved = new List<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>();
        _subscriptionsManager.GetSubscriptionDefinitions().Returns(_ => reserved.ToArray());
        _subscriptionsManager.Add(Arg.Do<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>(definition => reserved.Add(definition)));
        _subscriptionsManager.Remove(Arg.Do<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionId>(id => reserved.RemoveAll(_ => _.Identifier == id)));
    }

    async Task Because()
    {
        _first = await Catch.Exception(() => _service.Add(_request));
        _retry = await Catch.Exception(() => _service.Add(_request));
    }

    [Fact] void should_fail_the_first_add() => _first.ShouldNotBeNull();

    [Fact] void should_roll_the_reservation_back() =>
        _subscriptionsManager.Received(2).Remove(Arg.Any<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionId>());

    [Fact] void should_attempt_the_signed_append_again_on_an_identical_retry() =>
        _eventSequence.Received(16).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());

    [Fact] void should_fail_the_retry() => _retry.ShouldNotBeNull();
}
