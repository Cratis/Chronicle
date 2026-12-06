// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_the_submitted_definition_is_invalid : given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("model", "Model");
    bool _unchanged;

    Task Establish() => _manager.Register([_definition]);

    async Task Because() => _unchanged = await _manager.IsUnchanged([_definition with { ContainerName = "invalid'container" }]);

    [Fact] void should_require_registration_without_throwing() => _unchanged.ShouldBeFalse();
}
