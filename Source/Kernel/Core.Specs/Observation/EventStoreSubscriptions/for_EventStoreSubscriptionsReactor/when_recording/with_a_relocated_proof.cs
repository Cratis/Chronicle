// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.when_recording;

public class with_a_relocated_proof : given.a_reactor_with_a_signed_event
{
    EventStoreSubscriptionCreator?[] _creators;

    async Task Because()
    {
        var recorded = new List<EventStoreSubscriptionCreator?>();

        await _reactor.Added(_signed, ContextFor("target", "elsewhere"));
        recorded.Add(CreatorRecorded());
        _manager.ClearReceivedCalls();

        await _reactor.Added(_signed, ContextFor("target", "default") with { EventSourceId = "other-subscription" });
        recorded.Add(CreatorRecorded());
        _manager.ClearReceivedCalls();

        _storedPredecessor = 5;
        await _reactor.Added(_signed, _context);
        recorded.Add(CreatorRecorded());

        _creators = [.. recorded];
    }

    [Fact] void should_record_no_creator_for_any_relocation() => _creators.ShouldEachConformTo(creator => creator is null);
}
