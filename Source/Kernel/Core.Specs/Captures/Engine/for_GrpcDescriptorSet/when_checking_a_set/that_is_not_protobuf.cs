// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_checking_a_set;

public class that_is_not_protobuf : Specification
{
    string? _result;

    void Because() => _result = GrpcDescriptorSet.Problem([0xFF, 0xFF, 0xFF, 0xFF, 0x01]);

    [Fact] void should_have_a_problem() => _result.ShouldNotBeNull();
    [Fact] void should_say_it_is_not_a_descriptor_set() => _result.ShouldContain("FileDescriptorSet");
}
