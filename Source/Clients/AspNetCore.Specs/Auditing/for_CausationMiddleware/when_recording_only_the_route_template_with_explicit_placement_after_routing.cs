// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.AspNetCore.Auditing.for_CausationMiddleware;

public class when_recording_only_the_route_template_with_explicit_placement_after_routing : given.a_route_template_only_host
{
    async Task Establish() => await StartHost(automatic: false);
    async Task Because() => await SendRequestWithPersonalData();

    [Fact] void should_reach_the_endpoint() => _response.StatusCode.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_record_only_the_method_and_route_template() => _causationProperties.Keys.ShouldContainOnly(CausationMiddleware.CausationMethodProperty, CausationMiddleware.CausationRouteTemplateProperty);
    [Fact] void should_record_the_method() => _causationProperties[CausationMiddleware.CausationMethodProperty].ShouldEqual("GET");
    [Fact] void should_record_the_route_template() => _causationProperties[CausationMiddleware.CausationRouteTemplateProperty].ShouldEqual(Template);
}
