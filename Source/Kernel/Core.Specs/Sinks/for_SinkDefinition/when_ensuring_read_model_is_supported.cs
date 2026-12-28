// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Sinks.for_SinkDefinition;

public class when_ensuring_read_model_is_supported : Specification
{
    Exception _typeWithoutTarget;
    Exception _targetWithoutType;
    Exception _consistent;

    void Because()
    {
        var target = new ExternalServiceSinkConfiguration(new ExternalServiceName("CustomersApi"), "Put");
        _typeWithoutTarget = Catch.Exception(() => new SinkDefinition(new(Guid.NewGuid()), WellKnownSinkTypes.ExternalService).EnsureReadModelSupported());
        _targetWithoutType = Catch.Exception(() => new SinkDefinition(new(Guid.NewGuid()), WellKnownSinkTypes.MongoDB, null, target).EnsureReadModelSupported());
        _consistent = Catch.Exception(() => new SinkDefinition(new(Guid.NewGuid()), WellKnownSinkTypes.ExternalService, null, target).EnsureReadModelSupported());
    }

    [Fact] void should_refuse_the_type_without_a_target() => _typeWithoutTarget.ShouldBeOfExactType<InconsistentExternalServiceSink>();
    [Fact] void should_refuse_a_target_without_the_type() => _targetWithoutType.ShouldBeOfExactType<InconsistentExternalServiceSink>();
    [Fact] void should_accept_a_consistent_definition() => _consistent.ShouldBeNull();
}
