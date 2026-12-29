// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks.for_SinkDefinition.when_ensuring_external_service;

public class the_sink_type_without_a_service : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.ExternalService).EnsureReadModelSupported());

    [Fact] void should_refuse_explicitly() => _error.ShouldBeOfExactType<InconsistentExternalServiceSink>();
}
