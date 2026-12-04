// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_overlapping_identical_adds : given.a_service_with_an_enforced_caller
{
    EventStoreSubscriptionAdded _signed;

    void Establish()
    {
        _serializer.Serialize(Arg.Any<object>()).Returns(call =>
        {
            _signed = (EventStoreSubscriptionAdded)call[0];
            return new System.Text.Json.Nodes.JsonObject();
        });

        _eventSequence
            .AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(async _ =>
            {
                await Task.Delay(50);
                CommitSigned(5, _signed);
                return new AppendManyResult { ConcurrencyCheckPerformed = true };
            });

        // The manager keeps reservations like the real one.
        var reserved = new List<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>();
        _subscriptionsManager.GetSubscriptionDefinitions().Returns(_ => reserved.ToArray());
        _subscriptionsManager.Add(Arg.Do<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>(definition =>
        {
            reserved.RemoveAll(_ => _.Identifier == definition.Identifier);
            reserved.Add(definition);
        }));
    }

    async Task Because() => await Task.WhenAll(_service.Add(_request), _service.Add(_request));

    [Fact] void should_commit_the_proof_once() =>
        _eventSequence.Received(1).AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
}
