// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_new_container_shares_replay_collections_with_a_registered_container : given.a_read_models_manager
{
    static readonly ReadModelDefinition _stored = DefinitionFor("stored", "Stored") with { ContainerName = "orders" };
    Exception? _error;

    void Establish() => _silo.StorageManager.GetStorage<ReadModelsManagerState>(typeof(ReadModelsManager).FullName).State.ReadModels = [_stored];

    async Task Because() => _error = await Catch.Exception(() => _manager.RegisterSingle(DefinitionFor("requested", "Requested") with { ContainerName = "orders-promoting" }));

    [Fact] void should_refuse_the_registration() => _error.ShouldBeOfExactType<ReadModelContainerReservedForReplay>();
    [Fact] async Task should_leave_the_existing_definition_alone() => (await _manager.GetDefinitions()).ShouldContainOnly(_stored);
    [Fact] void should_not_persist_the_refused_definition() => _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(0);
}
