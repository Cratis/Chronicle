// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using GoogleProtobuf::Google.Protobuf.Reflection;

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_finding_a_method;

public class in_a_set_that_leaves_out_well_known_types : given.a_vessels_service
{
    MethodDescriptor _result;

    void Because() => _result = GrpcDescriptorSet.FindMethod(_descriptorSetWithoutImports, new("spectrum.Resolver", "FindVessels"));

    [Fact] void should_still_find_the_method() => _result.Name.ShouldEqual("FindVessels");
    [Fact] void should_take_the_well_known_type_from_the_kernel() => _result.InputType.FullName.ShouldEqual("google.protobuf.Empty");
}
