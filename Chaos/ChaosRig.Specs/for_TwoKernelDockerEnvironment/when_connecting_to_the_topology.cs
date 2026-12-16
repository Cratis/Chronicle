// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Chaos.for_TwoKernelDockerEnvironment;

/// <summary>
/// Specifies the endpoints made available to a Chronicle client.
/// </summary>
public class when_connecting_to_the_topology : Specification
{
    ChronicleConnectionString _connection;

    void Because() => _connection = new(TwoKernelDockerEnvironment.ConnectTo("127.0.0.1:49152", "127.0.0.1:49153"));

    [Fact] void should_offer_both_kernel_endpoints() => Assert.Equal(new[] { new ChronicleServerAddress("127.0.0.1", 49152), new ChronicleServerAddress("127.0.0.1", 49153) }, _connection.ServerAddresses);
}
