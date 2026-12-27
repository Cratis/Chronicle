// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_AnnouncedReadModels.when_setting;

public class and_an_earlier_one_finishes_last : Specification
{
    static readonly EventStoreName _eventStore = "some-event-store";
    static readonly ReadModelDefinition _former = for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("orders", "Orders");
    static readonly ReadModelDefinition _newer = _former with { DisplayName = "Order overview" };
    readonly AnnouncedReadModels _announced = new();
    long _newerTicket;
    long _ticket;
    ReadModelDefinition _definition;

    void Because()
    {
        var earlierTicket = _announced.Begin();
        _newerTicket = _announced.Begin();
        _announced.Set(_newerTicket, _eventStore, [_newer]);
        _announced.Set(earlierTicket, _eventStore, [_former]);
        _announced.TryGet(_eventStore, _former.Identifier, out _ticket, out _definition);
    }

    [Fact] void should_keep_the_newer_definition() => _definition.ShouldEqual(_newer);
    [Fact] void should_keep_the_newer_ticket() => _ticket.ShouldEqual(_newerTicket);
}
