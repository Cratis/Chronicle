// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_the_manager_was_activated_with_an_equal_definition : for_ReadModelsManager.given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("orders", "Orders");

    protected override IEnumerable<ReadModelDefinition> PersistedDefinitions => [_definition];

    Task Because() => _manager.Register([_definition with { }]);

    [Fact] void should_apply_it() => _readModelGrain.Received(1).SetDefinition(Arg.Any<ReadModelDefinition>());
    [Fact] void should_not_announce_anything() => _announcer.ReceivedCalls().ShouldBeEmpty();
}
