// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Namespaces;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering;

public class and_reconnects_send_fresh_identical_definitions : given.a_read_models_manager
{
    static readonly EventStoreNamespaceName _namespace = "tenant";

    static ReadModelDefinition FreshDefinition() => DefinitionFor("model", "Model") with
    {
        Schemas = new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [(ReadModelGeneration)1] = JsonSchema.FromJson("{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"}}}")
        },
        Indexes = [new IndexDefinition("name")]
    };

    async Task Establish()
    {
        var definition = FreshDefinition();
        _namespacesStorage.GetAll().Returns([new NamespaceState(_namespace, DateTimeOffset.UnixEpoch)]);
        _projectionsManagerGrain.GetProjectionDefinitions().Returns([ProjectionTargeting("projection", definition.Identifier)]);
        await _manager.Register([definition]);
        _readModelGrain.ClearReceivedCalls();
        _projectionPipelines.ClearReceivedCalls();
        _sinkChangeReplays.ClearReceivedCalls();
        _provenance.ClearReceivedCalls();
        _readModelsStorage.ClearReceivedCalls();
        _namespacesStorage.ClearReceivedCalls();
        _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().ResetCounts();
    }

    async Task Because()
    {
        // Orleans serializes turns on this non-reentrant manager; model the queued reconnects as turns.
        for (var reconnect = 0; reconnect < 40; reconnect++)
        {
            await _manager.Register([FreshDefinition()]);
        }
    }

    [Fact]
    async Task should_check_eligibility_in_each_namespace_without_preserving_provenance()
    {
        await _provenance.DidNotReceive().Preserve(_eventStore);
        await _provenance.Received(40).EnsureReadable(_eventStore, _namespace, Arg.Any<ReadModelDefinition>());
        await _provenance.Received(40).EnsureReadable(_eventStore, EventStoreNamespaceName.Default, Arg.Any<ReadModelDefinition>());
        await _provenance.Received(40).EnsureReadable(_eventStore, EventStoreNamespaceName.NotSet, Arg.Any<ReadModelDefinition>());
    }
    [Fact] void should_not_read_stored_definitions() => _readModelsStorage.ReceivedCalls().ShouldBeEmpty();
    [Fact] async Task should_only_read_namespaces_once_per_reconnect() => await _namespacesStorage.Received(40).GetAll();
    [Fact] async Task should_not_write_any_read_model_definition() => await _readModelGrain.DidNotReceive().SetDefinition(Arg.Any<ReadModelDefinition>());
    [Fact] void should_not_rewrite_the_managers_entire_definition_set() => _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().Writes.ShouldEqual(0);
    [Fact] void should_not_evict_pipelines() => _projectionPipelines.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_request_or_start_replays() => _sinkChangeReplays.ReceivedCalls().ShouldBeEmpty();
    [Fact] async Task should_keep_one_registered_definition() => (await _manager.GetDefinitions()).Count().ShouldEqual(1);
}
