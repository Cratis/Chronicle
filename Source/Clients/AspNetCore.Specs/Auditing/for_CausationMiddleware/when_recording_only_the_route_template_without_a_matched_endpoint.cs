// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.AspNetCore.Auditing.for_CausationMiddleware;

public class when_recording_only_the_route_template_without_a_matched_endpoint : given.a_route_template_only_causation_middleware
{
    async Task Because() => await _middleware.InvokeAsync(_httpContext);

    [Fact] void should_record_only_the_method() => _causationProperties.Keys.ShouldContainOnly(CausationMiddleware.CausationMethodProperty);
    [Fact] void should_record_the_method() => _causationProperties[CausationMiddleware.CausationMethodProperty].ShouldEqual(Method);
}
