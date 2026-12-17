// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Separate opt-in topology with two fault targets, shared MongoDB membership/storage, and an unfaulted ledger.
/// </summary>
internal sealed class TwoKernelDockerEnvironment : IAsyncDisposable
{
    readonly HostPortReservation _mongoPort = new();
    readonly HostPortReservation _ledgerPort = new();
    readonly HostPortReservation _firstPort = new();
    readonly HostPortReservation _secondPort = new();
    readonly INetwork _network;
    readonly IContainer _mongo;
    readonly IContainer _ledger;
    readonly bool _keep;
    readonly string _image;
    bool _started;

    /// <summary>
    /// Initializes a new instance of the <see cref="TwoKernelDockerEnvironment"/> class.
    /// </summary>
    /// <param name="runId">The unique run label and Orleans cluster identity.</param>
    /// <param name="image">The caller-supplied, checkout-matched local kernel image.</param>
    /// <param name="keep">Whether to retain a successfully started topology.</param>
    /// <param name="memoryLimitBytes">The optional cap applied and verified independently on each kernel.</param>
    /// <param name="mongoMemoryLimitBytes">The optional cap applied to each MongoDB container.</param>
    public TwoKernelDockerEnvironment(string runId, string image, bool keep, long? memoryLimitBytes = null, long? mongoMemoryLimitBytes = null)
    {
        RunId = runId;
        _image = image;
        _keep = keep;
        _network = new NetworkBuilder().WithName($"chronicle-chaos-{runId}").WithLabel(Cleanup.Label, runId).WithCleanUp(false).Build();
        _mongo = DockerEnvironment.MongoContainer((_network, runId), "mongo", _mongoPort, replicaSet: true, memoryLimitBytes: mongoMemoryLimitBytes);
        _ledger = DockerEnvironment.MongoContainer((_network, runId), "ledger", _ledgerPort, replicaSet: false, memoryLimitBytes: mongoMemoryLimitBytes);
        First = new(runId, "kernel-a", _firstPort.Port, memoryLimitBytes);
        Second = new(runId, "kernel-b", _secondPort.Port, memoryLimitBytes);
    }

    /// <summary>Gets the label and cluster identity of this run.</summary>
    internal string RunId { get; }

    /// <summary>Gets the first kernel fault target.</summary>
    internal DockerClusterKernel First { get; }

    /// <summary>Gets the second kernel fault target.</summary>
    internal DockerClusterKernel Second { get; }

    /// <summary>Gets the client connection string containing both kernels.</summary>
    internal string Connection => ConnectTo(First.Endpoint, Second.Endpoint);

    /// <summary>Gets the loopback connection for the shared membership and storage backend.</summary>
    internal string MongoConnection => $"mongodb://127.0.0.1:{_mongoPort.Port}/?directConnection=true&replicaSet=rs0";

    /// <summary>Gets the loopback connection for the independent ledger.</summary>
    internal string LedgerConnection => $"mongodb://127.0.0.1:{_ledgerPort.Port}/?directConnection=true";

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _mongoPort.Dispose();
        _ledgerPort.Dispose();
        _firstPort.Dispose();
        _secondPort.Dispose();
        if (_keep && _started) return;

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await Cleanup.Run(RunId, deadline.Token).WaitAsync(deadline.Token);
        await _mongo.DisposeAsync().AsTask().WaitAsync(deadline.Token);
        await _ledger.DisposeAsync().AsTask().WaitAsync(deadline.Token);
        await _network.DisposeAsync().AsTask().WaitAsync(deadline.Token);
    }

    /// <summary>Composes a local development connection string for the supplied endpoints.</summary>
    /// <param name="endpoints">The kernel host and port pairs.</param>
    /// <returns>A Chronicle connection string.</returns>
    internal static string ConnectTo(params string[] endpoints) =>
        $"chronicle://{string.Join(',', endpoints)}/?development=true&disableTls=true";

    /// <summary>Starts the topology and proves readiness, membership and baseline I/O.</summary>
    /// <param name="cancellation">The caller's setup cancellation token.</param>
    /// <returns>The setup task.</returns>
    internal async Task Start(CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromMinutes(5));
        cancellation = deadline.Token;

        // Resolve the local image once so neither kernel can pull or pick up a retagged image.
        var imageId = (await NativeCommand.Run("docker", ["image", "inspect", "--format", "{{.Id}}", _image], cancellation)).Trim();
        await _network.CreateAsync(cancellation);
        await StartDatabase(_ledger, "ledger", _ledgerPort, cancellation);
        await StartDatabase(_mongo, "mongo", _mongoPort, cancellation);
        await DockerEnvironment.InitializeReplicaSet(_mongo, cancellation);
        await StartKernels(imageId, cancellation);
        await ClusterBaseline.Verify(RunId, ConnectTo(First.Endpoint), ConnectTo(Second.Endpoint), cancellation);
        _started = true;
    }

    /// <summary>Writes both kernels' container output to the run directory, best effort.</summary>
    /// <param name="directory">The run output directory.</param>
    /// <param name="cancellation">The capture deadline.</param>
    /// <returns>The capture task.</returns>
    internal Task CaptureKernelLogs(string directory, CancellationToken cancellation) =>
        Task.WhenAll(
            DockerEnvironment.CaptureLogsFor("kernel-a", () => First.CaptureLogs(directory, cancellation)),
            DockerEnvironment.CaptureLogsFor("kernel-b", () => Second.CaptureLogs(directory, cancellation)));

    /// <summary>Reads active silo observations without interpreting them as a scenario verdict.</summary>
    /// <param name="cancellation">The observation deadline.</param>
    /// <returns>The current active silo observations.</returns>
    internal Task<ClusterMembership[]> ReadActiveMembers(CancellationToken cancellation) => MongoClusterMembership.ReadActive(MongoConnection, cancellation);

    static async Task StartDatabase(IContainer container, string name, HostPortReservation port, CancellationToken cancellation)
    {
        port.Dispose();
        await container.StartAsync(cancellation).WaitAsync(cancellation);
        await DockerEnvironment.LogMapping((container.Id, name, 27017, port.Port), "started", verify: true, cancellation);
    }

    async Task StartKernels(string imageId, CancellationToken cancellation)
    {
        await First.Start(imageId, _network.Name, _firstPort, cancellation);
        await First.WaitForReady(cancellation);
        await Second.Start(imageId, _network.Name, _secondPort, cancellation);
        await Second.WaitForReady(cancellation);
        await MongoClusterMembership.WaitForPair(MongoConnection, RunId, (First.Address, Second.Address), cancellation);
    }
}
