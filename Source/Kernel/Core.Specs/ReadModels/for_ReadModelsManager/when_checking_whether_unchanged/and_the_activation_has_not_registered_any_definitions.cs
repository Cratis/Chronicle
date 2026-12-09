// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_the_activation_has_not_registered_any_definitions : given.a_read_models_manager
{
    bool _unchanged;

    async Task Because() => _unchanged = await _manager.IsUnchanged([DefinitionFor("model", "Model")]);

    [Fact] void should_require_registration() => _unchanged.ShouldBeFalse();
    [Fact] async Task should_not_read_the_namespace_snapshot() => await _namespacesStorage.DidNotReceive().GetAll();
}
