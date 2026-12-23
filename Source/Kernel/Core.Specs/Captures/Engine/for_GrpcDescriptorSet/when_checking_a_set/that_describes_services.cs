// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_checking_a_set;

public class that_describes_services : given.a_vessels_service
{
    string? _result;

    void Because() => _result = GrpcDescriptorSet.Problem(_descriptorSet);

    [Fact] void should_have_no_problem() => _result.ShouldBeNull();
}
