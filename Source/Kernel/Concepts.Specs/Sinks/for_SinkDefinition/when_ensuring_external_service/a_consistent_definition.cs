// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks.for_SinkDefinition.when_ensuring_external_service;

public class a_consistent_definition : Specification
{
    Exception _error;

    void Because() => _error = Catch.Exception(() => new SinkDefinition(
        SinkConfigurationId.None,
        WellKnownSinkTypes.ExternalService,
        ExternalService: new ExternalServiceSinkConfiguration("CustomersApi", "Put", "Delete", "Get", ExternalServiceReplay.None)).EnsureReadModelSupported());

    [Fact] void should_accept_it() => _error.ShouldBeNull();
}
