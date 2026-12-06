// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_new_container_uses_the_replay_prefix : given.a_read_models_manager
{
    [Theory]
    [InlineData("replay-orders")]
    [InlineData("Replay-Orders")]
    public async Task should_refuse_the_registration_without_storing_it(string container)
    {
        var definition = DefinitionFor("orders", "Orders") with { ContainerName = container };

        var error = await Catch.Exception(() => _manager.RegisterSingle(definition));

        error.ShouldBeOfExactType<ReadModelContainerReservedForReplay>();
        (await _manager.GetDefinitions()).ShouldBeEmpty();
        _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(0);
    }
}
