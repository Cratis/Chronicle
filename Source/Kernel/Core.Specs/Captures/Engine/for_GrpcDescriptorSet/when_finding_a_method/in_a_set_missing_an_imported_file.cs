// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcDescriptorSet.when_finding_a_method;

public class in_a_set_missing_an_imported_file : Specification
{
    Exception _result;
    byte[] _set;

    void Establish() => _set = GrpcDescriptorSets.ImportingAMissingFile("common/vessel.proto");

    void Because() => _result = Catch.Exception(() => GrpcDescriptorSet.FindMethod(_set, new("spectrum.Resolver", "FindVessels")));

    [Fact] void should_fail_because_the_operation_is_invalid() => _result.ShouldBeOfExactType<InvalidOperationException>();
    [Fact] void should_name_the_missing_file() => _result.Message.ShouldContain("common/vessel.proto");
    [Fact] void should_say_how_to_write_the_set() => _result.Message.ShouldContain("--include_imports");
}
