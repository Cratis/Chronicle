// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelDefinitionProvenance;

public class when_many_definitions_share_a_database : for_ReadModelSinkProvenance.given.a_provenance_inventory
{
    readonly ISinkProvenanceStorage _primary = Substitute.For<ISinkProvenanceStorage>();
    readonly ISinkProvenanceStorage _alias = Substitute.For<ISinkProvenanceStorage>();
    readonly SinkConfigurationId _aliasConfiguration = Guid.NewGuid();

    void Establish()
    {
        var state = new SinkProvenanceState(new(Guid.NewGuid()), SinkProvenanceState.CurrentInventoryVersion, false);
        _primary.ReadState().Returns(state);
        _alias.ReadState().Returns(state);
        foreach (var @namespace in new[] { EventStoreNamespaceName.Default, EventStoreNamespaceName.NotSet })
        {
            _markers[(@namespace, SinkConfigurationId.None)] = _primary;
            _markers[(@namespace, _aliasConfiguration)] = _alias;
        }

        _models = Enumerable.Range(0, 10).Select(index => _model with
        {
            Identifier = $"model-{index}",
            ContainerName = $"container-{index}",
            Sink = index % 2 == 0 ? _model.Sink : _model.Sink with { Configuration = _aliasConfiguration }
        }).ToArray();
    }

    Task Because() => ReadModelDefinitionProvenance.Ensure(_storage, _provenance, Store, _models);

    [Fact] async Task should_check_quarantine_once_for_the_database() => await _primary.Received(1).IsQuarantined();
    [Fact] async Task should_not_recheck_quarantine_through_the_alias() => await _alias.DidNotReceive().IsQuarantined();
    [Fact] async Task should_read_the_primary_once_in_inventory_and_twice_for_admission() => await _primary.Received(3).ReadState();
    [Fact] async Task should_resolve_the_alias_once_per_pass() => await _alias.Received(2).ReadState();
}
