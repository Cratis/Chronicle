// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_updating_definition;

public class and_the_container_changes_to_a_replay_name : given.a_read_models_manager
{
    [Theory]
    [InlineData("replay-orders")]
    [InlineData("orders-promoting")]
    public async Task should_refuse_a_reserved_or_overlapping_name(string container)
    {
        var orders = DefinitionFor("orders", "Orders");
        var original = DefinitionFor("model", "Model");
        _silo.StorageManager.GetStorage<ReadModelsManagerState>(typeof(ReadModelsManager).FullName).State.ReadModels = [orders, original];

        var error = await Catch.Exception(() => _manager.UpdateDefinition(original with { ContainerName = container }));

        error.ShouldBeOfExactType<ReadModelContainerReservedForReplay>();
        (await _manager.GetDefinitions()).ShouldContainOnly(orders, original);
        _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(0);
    }
}
