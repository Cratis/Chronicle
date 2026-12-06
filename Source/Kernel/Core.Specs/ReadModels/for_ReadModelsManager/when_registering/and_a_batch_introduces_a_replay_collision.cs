// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_batch_introduces_a_replay_collision : given.a_read_models_manager
{
    Exception? _error;

    async Task Because() => _error = await Catch.Exception(() => _manager.Register([DefinitionFor("orders", "Orders"), DefinitionFor("orders-promoting", "Orders Promoting")]));

    [Fact] void should_refuse_the_batch() => _error.ShouldBeOfExactType<ReadModelContainerReservedForReplay>();
    [Fact] async Task should_not_register_either_definition() => (await _manager.GetDefinitions()).ShouldBeEmpty();
    [Fact] void should_not_persist_any_definitions() => _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(0);
}
