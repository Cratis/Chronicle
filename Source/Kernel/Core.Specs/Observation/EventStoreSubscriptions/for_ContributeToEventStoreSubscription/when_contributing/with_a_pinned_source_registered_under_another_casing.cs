// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.given;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_ContributeToEventStoreSubscription.when_contributing;

public class with_a_pinned_source_registered_under_another_casing : a_service_supporting_contributions
{
    const string WrittenSource = "Source-Event-Store";

    void Establish()
    {
        Register(Source);
        Register(Target);
        _eventSequence.AppendMany(Arg.Any<IEnumerable<EventToAppend>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>())
            .Returns(new AppendManyResult { ConcurrencyCheckPerformed = true, SequenceNumbers = [EventSequenceNumber.First] });
        _storage.ClearReceivedCalls();
    }

    async Task Because() => _outcome = await Contribute(WrittenSource, Target, EventGenerationDelivery.Pinned);

    [Fact] void should_accept_the_contribution() => _outcome.Accepted.ShouldBeTrue();
    [Fact] void should_not_register_the_written_name() => _storage.DidNotReceive().GetEventStore(WrittenSource);

    void Register(EventStoreName store)
    {
        var schema = JsonSchema.FromJson("{\"type\":\"object\"}");
        var types = _storage.GetEventStore(store).EventTypes;
        types.HasFor(_first.Id, _first.Generation).Returns(true);
        types.GetDefinition(_first.Id).Returns(new EventTypeDefinition(_first.Id, EventTypeOwner.Client, false, [new EventTypeGenerationDefinition(_first.Generation, schema)], []));
        types.GetFor(_first.Id, _first.Generation).Returns(new EventTypeSchema(_first, EventTypeOwner.Client, EventTypeSource.Code, schema));
    }
}
