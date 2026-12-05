// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Namespaces;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_namespace_was_recreated_with_the_same_name : given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("model", "Model");
    static readonly NamespaceState _original = new("recreated-namespace", DateTimeOffset.UnixEpoch);

    readonly RpcException _refusal = new(new Status(StatusCode.PermissionDenied, string.Empty));
    Exception? _failure;

    async Task Establish()
    {
        _namespacesStorage.GetAll().Returns([_original]);
        await _manager.Register([_definition]);
        _namespacesStorage.GetAll().Returns([_original with { Created = _original.Created.AddSeconds(1) }]);
        _provenance.EnsureReadable(_eventStore, _original.Name, _definition).Returns(Task.FromException(_refusal));
    }

    async Task Because() => _failure = await Catch.Exception(() => _manager.Register([_definition]));

    [Fact] void should_refuse_the_unchanged_definition_when_the_recreated_namespace_refuses_it() => _failure.ShouldEqual(_refusal);
}
