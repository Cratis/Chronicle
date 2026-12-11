// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureRoute.when_parsing;

public class a_route_without_a_method : Specification
{
    bool _result;

    void Because() => _result = GrpcCaptureRoute.TryParse("spectrum.Parameters", out _);

    [Fact] void should_not_parse() => _result.ShouldBeFalse();
}
