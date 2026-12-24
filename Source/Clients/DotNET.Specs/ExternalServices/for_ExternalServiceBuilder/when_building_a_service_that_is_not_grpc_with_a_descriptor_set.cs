// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_service_that_is_not_grpc_with_a_descriptor_set : Specification
{
    Exception _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Http("https://api.example.com").WithGrpcDescriptorSet([1, 2, 3]);
        _result = Catch.Exception(() => builder.Build("api", "Api"));
    }

    [Fact] void should_refuse() => _result.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_name_the_service() => _result.Message.ShouldContain("'Api'");
}
