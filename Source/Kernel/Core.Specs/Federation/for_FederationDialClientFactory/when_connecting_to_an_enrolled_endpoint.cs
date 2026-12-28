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
        var listening = (IPEndPoint)listener.LocalEndpoint;

        // Only stops a hang; no outcome depends on how long anything takes.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var endpoint = $"https://{host}:{listening.Port}";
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
        var firstContact = AcceptFirst(listener, timeout.Token);
#pragma warning restore CA2025
        using var marker = new TcpClient(AddressFamily.InterNetwork);
        EndPoint? first;
        try
        {
            // No TLS server is needed: the peer closes the accepted socket and the RPC fails either way.
            await Assert.ThrowsAsync<RpcException>(() => connection.Service.Pull(new(), context));
        }
        finally
        {
            // The RPC can fail before the listener has accepted its socket. Sockets are accepted in the order they connect, so
            // the marker is the first contact only when the RPC never opened one.
            await marker.ConnectAsync(listening, timeout.Token);
            first = await firstContact;
        }

        var contacted = !Equals(first, marker.Client.LocalEndPoint);
        contacted.ShouldEqual(allowRestricted);
    }

    static async Task<EndPoint?> AcceptFirst(TcpListener listener, CancellationToken cancellationToken)
    {
        using var socket = await listener.AcceptSocketAsync(cancellationToken);
        return socket.RemoteEndPoint;
    }

    sealed class LoopbackPolicy(IOptions<ChronicleOptions> options, IHostEnvironment environment) : FederationEndpointPolicy(options, environment)
    {
        protected override Task<IPAddress[]> ResolveHost(string host, CancellationToken cancellationToken) => Task.FromResult<IPAddress[]>([IPAddress.Loopback]);
    }
}
