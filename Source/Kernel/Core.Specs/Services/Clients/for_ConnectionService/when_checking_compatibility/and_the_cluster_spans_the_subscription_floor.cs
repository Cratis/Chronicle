// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using KernelConnectionService = Cratis.Chronicle.Services.Clients.ConnectionService;

namespace Cratis.Chronicle.Services.Clients.for_ConnectionService.when_checking_compatibility;

public class and_the_cluster_spans_the_subscription_floor : Specification
{
    [Theory]
    [InlineData(262)]
    [InlineData(263)]
    public async Task should_vary_withdrawal_support_without_changing_wire_compatibility(int oldestMinor)
    {
        var response = await CheckCompatibility(new([(new SemanticVersion(19, oldestMinor, 0), 1), (new SemanticVersion(19, 264, 0), 1)], 0, 0));

        response.Capabilities.Contains(KernelCapabilities.EventStoreSubscriptionWithdrawal).ShouldEqual(oldestMinor >= 263);
        response.IsCompatible.ShouldBeTrue();
    }

    [Fact]
    async Task should_not_advertise_withdrawal_with_an_unpublished_silo()
    {
        var response = await CheckCompatibility(new([(ClusterReleaseBoundary.CommittedSubscriptions, 1)], 1, 0));

        response.Capabilities.ShouldNotContain(KernelCapabilities.EventStoreSubscriptionWithdrawal);
    }

    static Task<CompatibilityResponse> CheckCompatibility(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        var service = new KernelConnectionService(
            Substitute.For<IGrainFactory>(),
            Substitute.For<ILocalSiloDetails>(),
            new ConnectedClientsQuery(Substitute.For<IGrainFactory>(), Options.Create(new ChronicleOptions())),
            new OpenConnections(),
            AllowingConnectionOwnership.Create(),
            Substitute.For<IConnectedClientsVisibility>(),
            NullLogger<KernelConnectionService>.Instance,
            Options.Create(new ChronicleOptions()),
            clusterReleases: releases);
        return service.CheckCompatibility(new CompatibilityRequest
        {
            ClientType = ".NET",
            ClientVersion = "1.0.0",
            ProtocolVersion = "0.0.1",
            DescriptorSet = Contracts.WireContractDescriptorSet.Bytes.ToArray()
        });
    }
}
