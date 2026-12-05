// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage.Namespaces;
using Grpc.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_namespace_storage_is_unavailable : given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("model", "Model");

    Exception? _failure;

    async Task Establish()
    {
        await _manager.Register([_definition]);
        _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().ResetCounts();
        _namespacesStorage.GetAll().Returns(Task.FromException<IEnumerable<NamespaceState>>(new InvalidOperationException()));
    }

    async Task Because() => _failure = await Catch.Exception(() => _manager.Register([_definition]));

    [Fact] void should_fail_closed_even_for_an_unchanged_definition() => ((RpcException)_failure!).StatusCode.ShouldEqual(StatusCode.PermissionDenied);
    [Fact] void should_not_expose_the_storage_failure() => ((RpcException)_failure!).Status.Detail.ShouldEqual(SystemStoreAccess.Refused);
    [Fact] void should_not_persist_any_definition() => _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().Writes.ShouldEqual(0);
}
