// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Clients;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.with_real_ownership;

public class a_throttle_shared_by_two_service_instances : given.a_service_with_real_ownership
{
    List<string> _warnings;

    async Task Establish() => await Open(AuthenticatedCalls.As("alice"));

    async Task Because()
    {
        await KeepAlive(AuthenticatedCalls.As("bob"));
        await Catch.Exception(() => SecondService().ConnectionKeepAlive(new ConnectionKeepAlive { ConnectionId = Id }, AuthenticatedCalls.As("bob")));
        _warnings = [.. _log.Entries.Where(_ => _.Level == LogLevel.Warning).Select(_ => _.Message)];
    }

    [Fact] void should_log_the_refusal_once() => _warnings.Count.ShouldEqual(1);
}
