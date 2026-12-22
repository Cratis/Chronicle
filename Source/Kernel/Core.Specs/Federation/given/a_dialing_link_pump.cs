// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// A link pump of the dialer link of a dial-only kernel, whose one connection is also what it serves its own outbox over.
/// </summary>
public class a_dialing_link_pump : a_link_pump
{
    protected readonly TimerClock _clock = new();
    protected readonly CapturingLogger<FederationLinkPump> _dialLogger = new();
    protected FakeServe _serve;
    protected FakeDialClients _dialClients;
    protected IFederationPullService _pullService;
    protected FederationServeClient _serveClient;
    protected FederationLinkPump _dialPump;

    protected static FederationDialOptions DialSettings(bool serve, params string[] eventTypes) => new()
    {
        Enabled = true,
        EventStore = LocalEventStore,
        LogicalSource = "logical-source",
        Serve = serve,
        ServeEventTypes = eventTypes
    };

    protected void UseRuntimeDialSettings(FederationDialOptions settings)
    {
        _options.Value.Returns(new ChronicleOptions());
        _registry.GetToldDial().Returns(settings);
    }

    void Establish()
    {
        _binding = FederationDial.Binding(DialSettings(serve: true))!;
        _options = Substitute.For<IOptions<ChronicleOptions>>();
        _options.Value.Returns(new ChronicleOptions { Federation = new() { Dial = DialSettings(serve: true) } });

        _serve = new();
        _dialClients = new(_pull, _serve);
        _pullService = Substitute.For<IFederationPullService>();
        _pullService
            .Read(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ulong>(), Arg.Any<int>(), Arg.Any<IEnumerable<string>>(), Arg.Any<IReadOnlyList<FederationGrant>>())
            .Returns(call => Task.FromResult(new FederatedEventBatch(FederatedEventBatchStatus.Ok, LocalEventStore, [], call.ArgAt<ulong>(3), 0)));
        _serveClient = new(_pullService, NullLogger<FederationServeClient>.Instance, _timing);
        _dialPump = new(
            _binding.Id,
            _registry,
            _status,
            _clients,
            _inbox,
            _subscriptions,
            _metrics,
            _options,
            _dialLogger,
            _timing,
            timeProvider: _clock,
            dialClients: _dialClients,
            serveClient: _serveClient);
    }

    void Destroy()
    {
        _dialPump.Dispose();
        _serveClient.Dispose();
    }
}
