// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_two_read_models_share_a_container : given.a_read_models_manager
{
    static readonly ReadModelDefinition _first = DefinitionFor("orders", "Orders");
    static readonly ReadModelDefinition _second = DefinitionFor("other-orders", "Other Orders") with { ContainerName = "orders" };

    Task Because() => _manager.Register([_first, _second]);

    [Fact] async Task should_register_both_models() => (await _manager.GetDefinitions()).ShouldContainOnly(_first, _second);
}
