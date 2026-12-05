// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_the_namespace_set_changed : given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("model", "Model");
    bool _unchanged;

    async Task Establish()
    {
        await _manager.Register([_definition]);
        _namespacesStorage.GetAll().Returns([new NamespaceState("added", DateTimeOffset.UnixEpoch)]);
    }

    async Task Because() => _unchanged = await _manager.IsUnchanged([_definition]);

    [Fact] void should_require_registration() => _unchanged.ShouldBeFalse();
}
