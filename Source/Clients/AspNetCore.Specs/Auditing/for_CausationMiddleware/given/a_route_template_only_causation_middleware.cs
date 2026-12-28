// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Cratis.Chronicle.AspNetCore.Auditing.for_CausationMiddleware.given;

public class a_route_template_only_causation_middleware : a_causation_middleware_with_required_properties_present
{
    void Establish()
    {
        _httpRequestHeaders.Origin.Returns((StringValues)Origin);
        _httpRequestHeaders.Referer.Returns((StringValues)Referer);
        _middleware = new(
            _causationManager,
            _ => Task.CompletedTask,
            Options.Create(new ChronicleAspNetCoreOptions { CausationRequestDetails = CausationRequestDetails.RouteTemplateOnly }));
    }
}
