// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_the_batch_matches_completed_registration : given.a_read_models_manager
{
    static readonly ReadModelDefinition[] _batch = [DefinitionFor("orders", "Orders"), DefinitionFor("invoices", "Invoices")];
    bool _unchanged;

    async Task Establish()
    {
        await _manager.Register(_batch);
        _provenance.ClearReceivedCalls();
        _readModelGrain.ClearReceivedCalls();
        _readModelsStorage.ClearReceivedCalls();
        _namespacesStorage.ClearReceivedCalls();
        _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().ResetCounts();
    }

    async Task Because() => _unchanged = await _manager.IsUnchanged(_batch.Select(definition => definition with { }));

    [Fact] void should_skip_registration() => _unchanged.ShouldBeTrue();
    [Fact] async Task should_not_preserve_provenance() => await _provenance.DidNotReceive().Preserve(_eventStore);
    [Fact] async Task should_not_set_any_definition() => await _readModelGrain.DidNotReceive().SetDefinition(Arg.Any<ReadModelDefinition>());
    [Fact] async Task should_read_namespaces_once() => await _namespacesStorage.Received(1).GetAll();
    [Fact] void should_not_read_stored_definitions() => _readModelsStorage.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_write_manager_state() => _silo.StorageStats<ReadModelsManager, ReadModelsManagerState>().Writes.ShouldEqual(0);
}
