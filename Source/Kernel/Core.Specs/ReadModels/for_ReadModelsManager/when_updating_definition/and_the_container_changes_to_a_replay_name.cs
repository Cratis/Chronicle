// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_updating_definition;

public class and_the_container_changes_to_a_replay_name : given.a_read_models_manager
{
    static readonly ReadModelDefinition _orders = DefinitionFor("orders", "Orders");
    static readonly ReadModelDefinition _original = DefinitionFor("model", "Model");

    protected override IEnumerable<ReadModelDefinition> PersistedDefinitions => [_orders, _original];

    [Theory]
    [InlineData("replay-orders")]
    [InlineData("orders-promoting")]
    public async Task should_refuse_a_reserved_or_overlapping_name(string container)
    {
        var error = await Catch.Exception(() => _manager.UpdateDefinition(_original with { ContainerName = container }));

        error.ShouldBeOfExactType<ReadModelContainerReservedForReplay>();
        (await _manager.GetDefinitions()).ShouldContainOnly(_orders, _original);
        _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(0);
    }
}
