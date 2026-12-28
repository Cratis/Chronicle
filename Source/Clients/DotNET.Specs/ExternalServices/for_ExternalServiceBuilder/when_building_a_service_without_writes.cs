// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_service_without_writes : Specification
{
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Http("https://customers.example.com");
        _result = builder.Build("a", "a");
    }

    [Fact] void should_stay_read_only() => _result.Endpoint.Writes.ShouldBeNull();
}
