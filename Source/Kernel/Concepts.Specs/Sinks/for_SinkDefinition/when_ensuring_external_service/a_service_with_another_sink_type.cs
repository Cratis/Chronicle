// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks.for_SinkDefinition.when_ensuring_external_service;

public class a_service_with_another_sink_type : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => new SinkDefinition(
        SinkConfigurationId.None,
        WellKnownSinkTypes.MongoDB,
        ExternalService: new ExternalServiceSinkConfiguration("CustomersApi", "Put")).EnsureReadModelSupported());

    [Fact] void should_refuse_explicitly() => _error.ShouldBeOfExactType<InconsistentExternalServiceSink>();
}
