// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using GoogleProtobuf::Google.Protobuf.Reflection;

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_finding_a_method;

public class that_exists : given.a_vessels_service
{
    MethodDescriptor _result;

    void Because() => _result = GrpcDescriptorSet.FindMethod(_descriptorSet, new("spectrum.Resolver", "FindVessels"));

    [Fact] void should_find_the_method() => _result.Name.ShouldEqual("FindVessels");
    [Fact] void should_know_what_it_answers_with() => _result.OutputType.FullName.ShouldEqual("spectrum.VesselsResponse");
    [Fact] void should_know_the_items_of_the_answer() => _result.OutputType.FindFieldByName("vessels").IsRepeated.ShouldBeTrue();
    [Fact] void should_be_a_unary_call() => _result.IsServerStreaming.ShouldBeFalse();
}
