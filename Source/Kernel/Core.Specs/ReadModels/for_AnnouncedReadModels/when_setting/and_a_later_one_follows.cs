// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_AnnouncedReadModels.when_setting;

public class and_a_later_one_follows : Specification
{
    static readonly EventStoreName _eventStore = "some-event-store";
    static readonly ReadModelDefinition _former = for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("orders", "Orders");
    static readonly ReadModelDefinition _newer = _former with { DisplayName = "Order overview" };
    readonly AnnouncedReadModels _announced = new();
    long _firstTicket;
    long _ticket;
    ReadModelDefinition _definition;
    bool _knownInAnotherEventStore;

    void Establish()
    {
        _announced.Set(_announced.Begin(), _eventStore, [_former]);
        _announced.TryGet(_eventStore, _former.Identifier, out _firstTicket, out _);
    }

    void Because()
    {
        _announced.Set(_announced.Begin(), _eventStore, [_newer]);
        _announced.TryGet(_eventStore, _former.Identifier, out _ticket, out _definition);
        _knownInAnotherEventStore = _announced.TryGet("another-event-store", _former.Identifier, out _, out _);
    }

    [Fact] void should_give_the_newer_definition() => _definition.ShouldEqual(_newer);
    [Fact] void should_give_a_higher_ticket() => _ticket.ShouldBeGreaterThan(_firstTicket);
    [Fact] void should_not_announce_it_in_another_event_store() => _knownInAnotherEventStore.ShouldBeFalse();
}
