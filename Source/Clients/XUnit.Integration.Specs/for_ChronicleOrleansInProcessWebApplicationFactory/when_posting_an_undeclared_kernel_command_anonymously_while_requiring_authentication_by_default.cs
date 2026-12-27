// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelCore;
using System.Net;
using RenameIdentity = KernelCore::Cratis.Chronicle.Identities.RenameIdentity;

namespace Cratis.Chronicle.XUnit.Integration.for_ChronicleOrleansInProcessWebApplicationFactory;

/// <summary>
/// The kernel is exempt from the application's default in this host, and nothing else refuses the caller. The standalone
/// server refuses through its own fallback policy.
/// </summary>
public class when_posting_an_undeclared_kernel_command_anonymously_while_requiring_authentication_by_default : given.commands_served_over_http_requiring_authentication_by_default
{
    HttpStatusCode _status;

    async Task Because() => _status = await Post(
        typeof(RenameIdentity),
        new { eventStore = EventStore, @namespace = Namespace, subject = IdentitySubject, name = "Renamed" });

    [Fact] void should_accept_the_anonymous_caller() => _status.ShouldEqual(HttpStatusCode.OK);
    [Fact] void should_run_the_command() => _identities.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(_identities.Rename)).ShouldEqual(1);
}
