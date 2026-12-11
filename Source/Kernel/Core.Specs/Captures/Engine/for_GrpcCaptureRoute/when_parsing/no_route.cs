// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Captures.Engine.for_GrpcCaptureRoute.when_parsing;

public class no_route : Specification
{
    bool _result;

    void Because() => _result = GrpcCaptureRoute.TryParse(null, out _);

    [Fact] void should_not_parse() => _result.ShouldBeFalse();
}
