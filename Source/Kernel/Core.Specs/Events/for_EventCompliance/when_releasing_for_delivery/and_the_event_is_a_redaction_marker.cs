// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_delivery;

public class and_the_event_is_a_redaction_marker : given.an_event_for_delivery
{
    void Establish() => _event = _event with { Context = _event.Context with { EventType = new(GlobalEventTypes.Redaction, EventTypeGeneration.First) } };

    Task Because() => ReleaseForDelivery();

    [Fact] void should_remove_the_generations() => _result[0].GenerationalContent.ShouldBeEmpty();
    [Fact] void should_remove_the_generational_hashes() => _result[0].GenerationalHashes.ShouldBeEmpty();
    [Fact] void should_remove_the_hash() => _result[0].Context.Hash.ShouldEqual(EventHash.NotSet);
    [Fact] void should_mark_history_as_withheld() => _result[0].HistoryWithheld.ShouldBeTrue();
}
