// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Federation.for_FederationDialClientFactory;

public class when_connecting_to_an_enrolled_endpoint : Specification
{
    [Theory]
    [InlineData("localhost", false)]
    [InlineData("federation-peer.invalid", true)]
    async Task should_only_open_a_socket_to_an_address_allowed_by_policy(string host, bool allowRestricted)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var endpoint = $"https://{host}:{((IPEndPoint)listener.LocalEndpoint).Port}";
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Test federation peer", key, HashAlgorithmName.SHA256);
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
        var identities = Substitute.For<IFederationEnrolledIdentities>();
        identities.Get().Returns(new FederationEnrolledIdentity(certificate, certificate, "peer", "serial", now.AddDays(-1), now.AddDays(1), endpoint, ""));
        var options = Options.Create(new ChronicleOptions { Federation = new() { Enrollment = new() { AllowRestrictedAddresses = allowRestricted } } });
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        await using var services = new ServiceCollection()
            .AddSingleton(identities)
            .AddSingleton(TimeProvider.System)
            .AddSingleton<FederationEndpointPolicy>(new LoopbackPolicy(options, environment))
            .BuildServiceProvider();
        var factory = ActivatorUtilities.CreateInstance<FederationDialClientFactory>(services);
        var binding = FederationDial.Binding(new FederationDialOptions { Enabled = true, EventStore = "local" })!;
        using var connection = await factory.Create(binding);
        var context = new CallContext(new CallOptions(cancellationToken: timeout.Token));

#pragma warning disable CA2025 // The finally block awaits this task before the listener is disposed.
        var contacted = ObserveConnection(listener, timeout.Token);
#pragma warning restore CA2025
        bool accepted;
        try
        {
            // No TLS server is needed: the peer closes the accepted socket and the RPC fails either way.
            await Assert.ThrowsAsync<RpcException>(() => connection.Service.Pull(new(), context));
        }
        finally
        {
            await timeout.CancelAsync();
            accepted = await contacted;
        }

        accepted.ShouldEqual(allowRestricted);
    }

    static async Task<bool> ObserveConnection(TcpListener listener, CancellationToken cancellationToken)
    {
        try
        {
            using var socket = await listener.AcceptSocketAsync(cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    sealed class LoopbackPolicy(IOptions<ChronicleOptions> options, IHostEnvironment environment) : FederationEndpointPolicy(options, environment)
    {
        protected override Task<IPAddress[]> ResolveHost(string host, CancellationToken cancellationToken) => Task.FromResult<IPAddress[]>([IPAddress.Loopback]);
    }
}
