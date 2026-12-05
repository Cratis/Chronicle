// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_namespace_was_added : given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("model", "Model");
    static readonly EventStoreNamespaceName _addedNamespace = "new-namespace";

    async Task Establish()
    {
        await _manager.Register([_definition]);
        _provenance.ClearReceivedCalls();
        _namespacesStorage.GetAll().Returns([new NamespaceState(_addedNamespace, DateTimeOffset.UnixEpoch)]);
    }

    Task Because() => _manager.Register([_definition]);

    [Fact] async Task should_preserve_provenance_again() => await _provenance.Received(1).Preserve(_eventStore);
    [Fact] async Task should_validate_the_new_namespace() => await _provenance.Received(1).EnsureReadable(_eventStore, _addedNamespace, _definition);
    [Fact] async Task should_revalidate_the_default_namespace() => await _provenance.Received(1).EnsureReadable(_eventStore, EventStoreNamespaceName.Default, _definition);
    [Fact] async Task should_revalidate_the_unset_namespace() => await _provenance.Received(1).EnsureReadable(_eventStore, EventStoreNamespaceName.NotSet, _definition);
}
