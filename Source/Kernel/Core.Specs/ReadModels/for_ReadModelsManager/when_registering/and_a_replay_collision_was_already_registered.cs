// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_replay_collision_was_already_registered : given.a_read_models_manager
{
    static readonly ReadModelDefinition _orders = DefinitionFor("orders", "Orders");
    static readonly ReadModelDefinition _victim = DefinitionFor("victim", "Victim") with { ContainerName = "replay-orders" };

    void Establish() => _silo.StorageManager.GetStorage<ReadModelsManagerState>(typeof(ReadModelsManager).FullName).State.ReadModels = [_orders, _victim];

    Task Because() => _manager.Register([_orders, _victim]);

    [Fact] async Task should_leave_the_existing_definitions_unchanged() => (await _manager.GetDefinitions()).ShouldContainOnly(_orders, _victim);
    [Fact] void should_not_rewrite_definitions() => _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(0);
}
