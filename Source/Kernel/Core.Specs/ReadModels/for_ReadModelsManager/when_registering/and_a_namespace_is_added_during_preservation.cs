// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Namespaces;
using Grpc.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_namespace_is_added_during_preservation : given.a_read_models_manager
{
    static readonly ReadModelDefinition _unchanged = DefinitionFor("unchanged", "Unchanged");
    static readonly ReadModelDefinition _before = DefinitionFor("changed", "Before");
    static readonly ReadModelDefinition _after = DefinitionFor("changed", "After");
    static readonly EventStoreNamespaceName _addedNamespace = "added-during-preservation";

    readonly RpcException _refusal = new(new Status(StatusCode.PermissionDenied, string.Empty));
    NamespaceState[] _namespaces = [];
    Exception? _failure;

    async Task Establish()
    {
        await _manager.Register([_unchanged, _before]);
        _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().ResetCounts();
        _readModelGrain.ClearReceivedCalls();
        _namespacesStorage.GetAll().Returns(_ => _namespaces);
        _provenance.Preserve(_eventStore).Returns(_ =>
        {
            _namespaces = [new NamespaceState(_addedNamespace, DateTimeOffset.UnixEpoch)];
            return Task.CompletedTask;
        });
        _provenance.EnsureReadable(_eventStore, _addedNamespace, _unchanged).Returns(Task.FromException(_refusal));
    }

    async Task Because() => _failure = await Catch.Exception(() => _manager.Register([_after, _unchanged]));

    [Fact] void should_refuse_the_batch_due_to_the_unchanged_definition_in_the_new_namespace() => _failure.ShouldEqual(_refusal);
    [Fact] void should_not_persist_the_changed_definition() => _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().Writes.ShouldEqual(0);
    [Fact] async Task should_not_send_the_changed_definition_to_its_grain() => await _readModelGrain.DidNotReceive().SetDefinition(_after);
}
