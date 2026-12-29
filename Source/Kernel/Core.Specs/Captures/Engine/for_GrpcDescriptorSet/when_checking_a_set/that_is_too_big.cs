// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_checking_a_set;

public class that_is_too_big : Specification
{
    string? _result;

    void Because() => _result = GrpcDescriptorSet.Problem(new byte[GrpcDescriptorSet.MaximumSize + 1]);

    [Fact] void should_have_a_problem() => _result.ShouldNotBeNull();
    [Fact] void should_say_how_much_is_allowed() => _result.ShouldContain(GrpcDescriptorSet.MaximumSize.ToString());
}
