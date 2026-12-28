// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.AspNetCore.Auditing.for_CausationMiddleware;

public class when_the_request_details_setting_is_undefined : given.a_causation_middleware_with_required_properties_present
{
    void Establish() => _middleware = new(
        _causationManager,
        _ => Task.CompletedTask,
        Options.Create(new ChronicleAspNetCoreOptions { CausationRequestDetails = (CausationRequestDetails)99 }));

    async Task Because() => await _middleware.InvokeAsync(_httpContext);

    [Fact] void should_record_only_the_method() => _causationProperties.Keys.ShouldContainOnly("method");
}
