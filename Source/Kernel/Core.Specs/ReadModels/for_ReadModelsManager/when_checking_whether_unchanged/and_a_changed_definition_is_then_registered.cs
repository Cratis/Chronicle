// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_a_changed_definition_is_then_registered : given.a_read_models_manager
{
    static readonly ReadModelDefinition _original = DefinitionFor("model", "Model");
    static readonly ReadModelDefinition _changed = _original with { DisplayName = "Updated model" };

    async Task Establish()
    {
        await _manager.Register([_original]);
        await _manager.IsUnchanged([_changed]);
        _readModelGrain.ClearReceivedCalls();
    }

    Task Because() => _manager.Register([_changed]);

    [Fact] void should_persist_the_change() => _silo.StorageManager.GetStorageStats(typeof(ReadModelsManager).FullName)!.Writes.ShouldEqual(2);
    [Fact] async Task should_set_the_changed_definition() => await _readModelGrain.Received(1).SetDefinition(_changed);
}
