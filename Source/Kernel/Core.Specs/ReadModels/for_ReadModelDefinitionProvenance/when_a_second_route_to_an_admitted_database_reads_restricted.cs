// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelDefinitionProvenance;

public class when_a_second_route_to_an_admitted_database_reads_restricted : for_ReadModelSinkProvenance.given.a_provenance_inventory
{
    readonly ISinkProvenanceStorage _admitted = Substitute.For<ISinkProvenanceStorage>();
    readonly ISinkProvenanceStorage _restricted = Substitute.For<ISinkProvenanceStorage>();
    Exception? _error;

    void Establish()
    {
        var database = new SinkProvenanceDatabaseId(Guid.NewGuid());
        _admitted.ReadState().Returns(new SinkProvenanceState(database, SinkProvenanceState.CurrentInventoryVersion, false));
        _restricted.ReadState().Returns(new SinkProvenanceState(database, SinkProvenanceState.CurrentInventoryVersion, true));
        _restricted.IsQuarantined().Returns(true);

        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        namespaceStorage.Sinks.GetProvenance(Arg.Any<ReadModelDefinition>()).Returns(call =>
            call.Arg<ReadModelDefinition>().ContainerName == _model.ContainerName ? _admitted : _restricted);
        _eventStore.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(namespaceStorage);
        _models = [_model, _model with { Identifier = "other", ContainerName = "other" }];
    }

    async Task Because()
    {
        var provider = new ReadModelsManagerStorageProvider(_storage, _provenance);
        var state = new GrainState<ReadModelsManagerState> { State = new() { ReadModels = _models, Modified = _models } };
        _error = await Catch.Exception(() => provider.WriteStateAsync("read-models", GrainId.Create("read-models", Store.Value), state));
    }

    [Fact] void should_refuse_the_batch() => (_error is RpcException { StatusCode: StatusCode.PermissionDenied }).ShouldBeTrue();
    [Fact] async Task should_not_save_any_definitions() => await _eventStore.ReadModels.DidNotReceive().Save(Arg.Any<ReadModelDefinition>());
}
