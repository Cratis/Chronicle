// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;

namespace Cratis.Chronicle.Server.Authentication.for_ServiceCollectionExtensions;

public class when_the_identity_ticket_reader_throws : given.a_kernel_authentication_pipeline
{
    [Fact]
    async Task should_refuse_the_ticket_as_unauthenticated()
    {
        var result = await Call(Caller.UnreadableIdentityTicket);

        result.Status.ShouldEqual(HttpStatusCode.Unauthorized);
    }
}
