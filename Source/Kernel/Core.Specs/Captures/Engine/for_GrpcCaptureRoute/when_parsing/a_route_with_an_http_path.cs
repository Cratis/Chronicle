// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureRoute.when_parsing;

public class a_route_with_an_http_path : Specification
{
    Exception _result;

    void Because() => _result = Catch.Exception(() => GrpcCaptureRoute.Parse("Spectrum", "/v1/parameters?all=true"));

    [Fact] void should_be_invalid() => _result.ShouldBeOfExactType<InvalidGrpcCaptureRoute>();
}
