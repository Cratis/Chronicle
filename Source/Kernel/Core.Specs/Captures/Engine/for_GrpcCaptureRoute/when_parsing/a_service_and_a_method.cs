// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureRoute.when_parsing;

public class a_service_and_a_method : Specification
{
    GrpcCaptureRoute _result;

    void Because() => _result = GrpcCaptureRoute.Parse("Spectrum", "spectrum.Parameters/FindParametersStream");

    [Fact] void should_have_the_service() => _result.Service.ShouldEqual("spectrum.Parameters");
    [Fact] void should_have_the_method() => _result.Method.ShouldEqual("FindParametersStream");
    [Fact] void should_have_the_wire_name() => _result.FullName.ShouldEqual("/spectrum.Parameters/FindParametersStream");
}
