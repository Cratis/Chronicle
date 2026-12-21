// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_PausableDeliveries;

public class when_checking_whether_a_delivery_may_pause : Specification
{
    static readonly SiloAddress _silo = SiloAddress.FromParsableString("127.0.0.1:11111@1");

    bool _debugged;
    bool _withoutDebugger;
    bool _integrationFixture;

    void Because()
    {
        _debugged = Target(new ConnectedClient { IsRunningWithDebugger = true, ClientType = ".NET" }).MayPause();
        _withoutDebugger = Target(new ConnectedClient { IsRunningWithDebugger = false, ClientType = ".NET" }).MayPause();
        _integrationFixture = Target(new ConnectedClient { IsRunningWithDebugger = true, ClientType = ConnectedClient.IntegrationTestClientType }).MayPause();
    }

    [Fact] void should_pause_for_a_client_with_a_debugger() => _debugged.ShouldBeTrue();
    [Fact] void should_not_pause_for_a_client_without_a_debugger() => _withoutDebugger.ShouldBeFalse();
    [Fact] void should_not_pause_for_an_integration_fixture_client_that_only_reports_a_debugger_for_keep_alive() => _integrationFixture.ShouldBeFalse();

    static ObserverSubscriberTarget Target(ConnectedClient client) => new(_silo, client);
}
