// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_finding_a_method;

public class for_a_service_it_does_not_describe : given.a_vessels_service
{
    Exception _result;

    void Because() => _result = Catch.Exception(() => GrpcDescriptorSet.FindMethod(_descriptorSet, new("spectrum.Other", "FindVessels")));

    [Fact] void should_fail_because_the_operation_is_invalid() => _result.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_name_the_service() => _result.Message.ShouldContain("spectrum.Other");
}
