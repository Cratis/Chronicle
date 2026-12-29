// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_an_identity_ticket_is_used_without_the_internal_authority : given.a_kernel_authentication_pipeline
{
    [Theory]
    [InlineData(Caller.IdentityTicketWithoutAuthority)]
    [InlineData(Caller.ExpiredIdentityTicketWithoutAuthority)]
    [InlineData(Caller.AlteredIdentityTicketWithoutAuthority)]
    async Task should_not_run_the_operation(Caller caller) => (await Call(caller)).OperationRan.ShouldBeFalse();

    [Theory]
    [InlineData(Caller.IdentityTicketWithoutAuthority)]
    [InlineData(Caller.ExpiredIdentityTicketWithoutAuthority)]
    [InlineData(Caller.AlteredIdentityTicketWithoutAuthority)]
    async Task should_fail_as_every_bearer_does_without_its_handler(Caller caller) => (await Call(caller)).Status.ShouldEqual(HttpStatusCode.InternalServerError);
}
