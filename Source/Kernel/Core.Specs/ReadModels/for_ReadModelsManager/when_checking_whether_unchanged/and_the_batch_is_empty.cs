// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_the_batch_is_empty : given.a_read_models_manager
{
    bool _unchanged;

    Task Establish() => _manager.Register([DefinitionFor("model", "Model")]);

    async Task Because() => _unchanged = await _manager.IsUnchanged([]);

    [Fact] void should_require_registration() => _unchanged.ShouldBeFalse();
}
