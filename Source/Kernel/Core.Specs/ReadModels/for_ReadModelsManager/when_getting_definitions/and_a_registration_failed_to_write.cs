// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_getting_definitions;

public class and_a_registration_failed_to_write : given.a_read_models_manager_with_controlled_storage
{
    IEnumerable<ReadModelDefinition> _result;

    async Task Establish()
    {
        _storage.WriteStateAsync().Returns(Task.FromException(new InvalidOperationException("Unavailable")));
        await Catch.Exception(() => _manager.Register([_stored, for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("added", "Added")]));
    }

    async Task Because() => _result = await _manager.GetDefinitions();

    [Fact] void should_return_only_the_stored_definitions() => _result.Select(_ => _.Identifier).ShouldContainOnly([_stored.Identifier]);
}
