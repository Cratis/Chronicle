// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_getting_definitions;

public class and_the_grain_was_activated : given.a_read_models_manager_with_controlled_storage
{
    IEnumerable<ReadModelDefinition> _result;

    async Task Because() => _result = await _manager.GetDefinitions();

    [Fact] void should_return_the_definitions_loaded_from_storage() => _result.Select(_ => _.Identifier).ShouldContainOnly([_stored.Identifier]);
    [Fact] void should_not_wait_for_registration() => typeof(IReadModelsManager).GetMethod(nameof(IReadModelsManager.GetDefinitions))!
        .GetCustomAttributes(typeof(Orleans.Concurrency.AlwaysInterleaveAttribute), false).ShouldNotBeEmpty();
}
