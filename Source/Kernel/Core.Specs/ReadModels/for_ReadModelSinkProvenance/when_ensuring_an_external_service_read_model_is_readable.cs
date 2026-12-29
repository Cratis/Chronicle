// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

/// <summary>
/// The external service is the storage, so there is no database whose provenance could be inspected. Registering a read model
/// stored in it and starting the pipeline that writes it must be admitted, while serving it as a public read model stays refused.
/// </summary>
public class when_ensuring_an_external_service_read_model_is_readable : given.a_provenance_inventory
{
    ReadModelDefinition _externalModel;
    Exception? _error;

    void Establish() => _externalModel = _model with { Sink = new(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService) };

    async Task Because() => _error = await Catch.Exception(() => _provenance.EnsureReadable(Store, EventStoreNamespaceName.Default, _externalModel));

    [Fact] void should_admit_it() => _error.ShouldBeNull();
    [Fact] void should_not_ask_for_a_database_marker() => _eventStore.DidNotReceive().GetNamespace(Arg.Any<EventStoreNamespaceName>());
    [Fact] void should_still_refuse_serving_it_as_a_public_read_model() => SinkProvenanceExemptions.AllowsPublicReads(WellKnownSinkTypes.ExternalService).ShouldBeFalse();
}
