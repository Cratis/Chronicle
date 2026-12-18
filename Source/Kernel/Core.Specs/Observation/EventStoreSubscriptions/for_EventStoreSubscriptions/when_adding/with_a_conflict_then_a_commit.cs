// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_a_conflict_then_a_commit : given.a_service_with_an_enforced_caller
{
    List<ConcurrencyScopes> _scopes;
    List<EventStoreSubscriptionAdded> _signed;

    void Establish()
    {
        _scopes = [];
        _signed = [];
        _serializer.Serialize(Arg.Any<object>()).Returns(call =>
        {
            _signed.Add((EventStoreSubscriptionAdded)call[0]);
            return new System.Text.Json.Nodes.JsonObject();
        });

        var calls = 0;
        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Do<ConcurrencyScopes>(scopes => _scopes.Add(scopes)))
            .Returns(_ =>
            {
                if (++calls > 1)
                {
                    return new AppendManyResult { ConcurrencyCheckPerformed = true };
                }

                // A competing change commits first, moving the tail the next signature has to bind to.
                _log.Add(Committed(4, typeof(EventStoreSubscriptionRemoved).GetEventType()));
                return new AppendManyResult { ConcurrencyCheckPerformed = true, ConcurrencyViolations = [new ConcurrencyViolation("subscription", 3, 4)] };
            });
    }

    async Task Because() => await _service.Add(_request);

    [Fact] void should_append_twice() => _scopes.Count.ShouldEqual(2);

    [Fact] void should_bind_each_attempt_to_the_tail_it_read() =>
        _scopes.Select(_ => _.Scopes["subscription"].SequenceNumber).ShouldContainOnly((EventSequenceNumber)3, (EventSequenceNumber)4);

    [Fact] void should_sign_each_attempt_for_its_own_predecessor() =>
        _signed.Select((registration, index) => _proof.Verify(
            "target-event-store",
            EventStoreNamespaceName.Default,
            EventSequenceId.System,
            typeof(EventStoreSubscriptionAdded).GetEventType(),
            "subscription",
            (ulong)(3 + index),
            EventStoreSubscriptionProvenance.Body("subscription", registration),
            registration.Proof)).ShouldEachConformTo(valid => valid);
}
