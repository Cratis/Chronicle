// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_NamedClientPresence;

public class when_no_named_client_is_connected : given.two_silos_with_clients
{
    NamedClientsState _result;

    async Task Because() => _result = await _presence.Of(Record("target", Standby("standby")));

    [Fact] void should_be_absent() => _result.ShouldEqual(NamedClientsState.Absent);
}
