// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Namespaces;
using Grpc.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_a_completed_destination_became_ineligible : given.a_read_models_manager
{
    static readonly ReadModelDefinition _definition = DefinitionFor("orders", "Orders");
    static readonly EventStoreNamespaceName _namespace = "tenant";
    readonly RpcException _refusal = new(new Status(StatusCode.PermissionDenied, string.Empty));

    protected override IEnumerable<ReadModelDefinition> PersistedDefinitions => [_definition];

    void Establish()
    {
        _namespacesStorage.GetAll().Returns([new NamespaceState(_namespace, DateTimeOffset.UnixEpoch)]);
        _readModelsStorage.FindOrDefault(_definition.Identifier).Returns(_definition);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_return_the_same_refusal_without_applying_the_definition(bool warmActivation, bool checkUnchanged)
    {
        if (warmActivation)
        {
            await _manager.Register([_definition]);
        }

        _provenance.EnsureReadable(_eventStore, _namespace, _definition).Returns(Task.FromException(_refusal));
        _readModelGrain.ClearReceivedCalls();
        _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().ResetCounts();

        var failure = await Catch.Exception(() => checkUnchanged
            ? _manager.IsUnchanged([_definition])
            : _manager.Register([_definition]));

        failure.ShouldEqual(_refusal);
        await _readModelGrain.DidNotReceive().SetDefinition(Arg.Any<ReadModelDefinition>());
        _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().Writes.ShouldEqual(0);
    }
}
