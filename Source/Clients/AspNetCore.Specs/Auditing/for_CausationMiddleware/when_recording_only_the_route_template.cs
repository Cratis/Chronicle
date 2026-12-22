// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Cratis.Chronicle.AspNetCore.Auditing.for_CausationMiddleware;

public class when_recording_only_the_route_template : given.a_route_template_only_causation_middleware
{
    const string Template = "/customers/{email}";

    void Establish()
    {
        _httpRequest.Path.Returns((PathString)"/customers/jane@example.com");
        _httpRequest.QueryString.Returns(new QueryString("?email=jane@example.com"));
        _httpContext.Features.Returns(new FeatureCollection());
        _httpContext.SetEndpoint(new RouteEndpoint(
            _ => Task.CompletedTask,
            RoutePatternFactory.Parse(Template),
            0,
            new EndpointMetadataCollection(),
            "Customers"));
    }

    async Task Because() => await _middleware.InvokeAsync(_httpContext);

    [Fact] void should_record_only_the_method_and_route_template() => _causationProperties.Keys.ShouldContainOnly(CausationMiddleware.CausationMethodProperty, CausationMiddleware.CausationRouteTemplateProperty);
    [Fact] void should_record_the_method() => _causationProperties[CausationMiddleware.CausationMethodProperty].ShouldEqual(Method);
    [Fact] void should_record_the_route_template() => _causationProperties[CausationMiddleware.CausationRouteTemplateProperty].ShouldEqual(Template);
}
