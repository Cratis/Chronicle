// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.for_ChronicleClient.when_disposing;

public class and_the_connection_is_not_its_own : Specification
{
    IChronicleConnection _connection;
    ChronicleClient _client;
    CancellationToken _clientLifetime;

    void Establish()
    {
        _connection = Substitute.For<IChronicleConnection, IChronicleServicesAccessor>();
        _client = new ChronicleClient(_connection, new ChronicleOptions { AutoDiscoverAndRegister = false });
        _clientLifetime = _client.ClientLifetime;
    }

    void Because() => _client.Dispose();

    [Fact] void should_end_the_client_lifetime() => _clientLifetime.IsCancellationRequested.ShouldBeTrue();
    [Fact] void should_dispose_the_connection() => _connection.Received(1).Dispose();
}
