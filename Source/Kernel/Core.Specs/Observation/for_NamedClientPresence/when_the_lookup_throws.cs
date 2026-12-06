// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_NamedClientPresence;

public class when_the_lookup_throws : given.two_silos_with_clients
{
    NamedClientsState _result;

    void Establish() => _management.GetHosts(true).Returns<Dictionary<SiloAddress, SiloStatus>>(_ => throw new InvalidOperationException("cannot tell"));

    async Task Because() => _result = await _presence.Of(Record("target"));

    [Fact] void should_be_unknown() => _result.ShouldEqual(NamedClientsState.Unknown);
}
