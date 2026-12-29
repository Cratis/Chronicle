// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_the_identity_ticket_reader_throws : given.a_kernel_authentication_pipeline
{
    Outcome _result;

    async Task Because() => _result = await Call(Caller.UnreadableIdentityTicket);

    [Fact] void should_refuse_the_caller() => _result.Status.ShouldEqual(HttpStatusCode.Unauthorized);
    [Fact] void should_not_run_the_operation() => _result.OperationRan.ShouldBeFalse();
    [Fact] void should_not_redirect_the_caller() => _result.HasLocation.ShouldBeFalse();
    [Fact] void should_report_an_invalid_bearer() => _result.Challenges.StartsWith("Bearer error=\"invalid_token\",", StringComparison.Ordinal).ShouldBeTrue();
}
