// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
using Grpc.Core;

namespace Cratis.Chronicle.ReadModels.for_ReadModelDefinitionProvenance;

public class when_one_of_two_databases_is_quarantined : for_ReadModelSinkProvenance.given.a_provenance_inventory
{
    readonly ISinkProvenanceStorage _clean = Substitute.For<ISinkProvenanceStorage>();
    readonly ISinkProvenanceStorage _quarantined = Substitute.For<ISinkProvenanceStorage>();
    Exception? _error;

    void Establish()
    {
        _clean.ReadState().Returns(new SinkProvenanceState(new(Guid.NewGuid()), SinkProvenanceState.CurrentInventoryVersion, false));
        _quarantined.ReadState().Returns(new SinkProvenanceState(new(Guid.NewGuid()), SinkProvenanceState.CurrentInventoryVersion, false));
        _quarantined.IsQuarantined().Returns(true);

        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        namespaceStorage.Sinks.GetProvenance(Arg.Any<ReadModelDefinition>()).Returns(call =>
            call.Arg<ReadModelDefinition>().ContainerName == _model.ContainerName ? _clean : _quarantined);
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
    [Fact] async Task should_check_the_clean_database_once() => await _clean.Received(1).IsQuarantined();
    [Fact] async Task should_check_the_other_database_in_the_same_namespace() => await _quarantined.Received(1).IsQuarantined();
    [Fact] async Task should_not_save_any_definitions() => await _eventStore.ReadModels.DidNotReceive().Save(Arg.Any<ReadModelDefinition>());
}
