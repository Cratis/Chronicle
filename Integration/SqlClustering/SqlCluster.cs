// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

namespace Cratis.Chronicle.Integration.SqlClustering;

public sealed class SqlCluster(bool postgres, string? image = null, bool stablePorts = false) : IAsyncDisposable
{
    /// <summary>
    /// The image of the build under test, from the environment when CI supplies one.
    /// </summary>
    public static readonly string CurrentImage = Environment.GetEnvironmentVariable("CRATIS_CHRONICLE_LOCAL_IMAGE") ?? "cratis/chronicle:local-development-slim";

    readonly string _image = image ?? CurrentImage;
    readonly INetwork _network = new NetworkBuilder().Build();
    readonly List<IContainer> _nodes = [];
    readonly List<int> _ports = [];
    readonly SqlClusterLogs _logs = new();
    string _id = $"sql-clustering-{Guid.NewGuid():N}";
    SqlClusterDatabase _database = null!;

    public IReadOnlyList<IContainer> Nodes => _nodes;

    internal System.Data.Common.DbConnection CreateDiagnosticConnection() => _database.CreateConnection();

    public ChronicleConnectionString ConnectionString => ConnectTo(string.Join(',', Enumerable.Range(0, _nodes.Count).Select(Endpoint)));

    /// <summary>
    /// Gets a client connection string that addresses only the selected silo.
    /// </summary>
    /// <param name="index">The index of the silo to connect to.</param>
    /// <returns>The connection string for that silo.</returns>
    public ChronicleConnectionString ConnectionStringFor(int index) => ConnectTo(Endpoint(index));

    public async Task Start()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        await _network.CreateAsync(timeout.Token);
        _database = new(postgres, _network);
        await _database.Start(timeout.Token);
        try
        {
            await StartNodes(timeout.Token);
        }
        catch (Exception firstFailure)
        {
            var portCollision = stablePorts && firstFailure.Message.Contains("port is already allocated", StringComparison.OrdinalIgnoreCase);
            if (!portCollision && !await IsTransientStartupFailure())
            {
                throw;
            }

            // Retry once for infrastructure failures, keeping the first attempt's logs visible.
            var reason = portCollision ? "an allocated host port" : "a SQL connection timeout (node exit code 70)";
            Console.WriteLine($"Cluster start failed on {reason}; retrying once on a fresh cluster id: {firstFailure.Message}");
            await _logs.CaptureAttempt(_nodes, "First start attempt");
            foreach (var node in _nodes)
            {
                await node.DisposeAsync();
            }

            _nodes.Clear();
            _id = $"sql-clustering-{Guid.NewGuid():N}";
            await StartNodes(timeout.Token);
        }
    }

    /// <summary>
    /// Replaces a node with a container running another image, the way a rolling deployment replaces a pod: the old
    /// silo leaves gracefully and a new one joins under the same host name and client port.
    /// </summary>
    /// <param name="index">The node to replace.</param>
    /// <param name="replacementImage">The image the replacement runs.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="InvalidOperationException">The cluster does not use stable ports.</exception>
    public async Task Replace(int index, string replacementImage)
    {
        if (!stablePorts)
        {
            throw new InvalidOperationException("replacing a node needs stable ports");
        }

        var previous = _nodes[index];
        await previous.StopAsync().WaitAsync(TimeSpan.FromSeconds(90));
        await _logs.CaptureReplaced(previous);
        await previous.DisposeAsync();

        var replacement = BuildNode(index, replacementImage);
        _nodes[index] = replacement;
        await replacement.StartAsync().WaitAsync(TimeSpan.FromMinutes(3));
    }

    public async Task<IReadOnlyList<MembershipEntry>> WaitForMembership(Func<IReadOnlyList<MembershipEntry>, bool> predicate, TimeSpan timeout)
    {
        using var deadline = new CancellationTokenSource(timeout);

        // Infrastructure readiness backoff: query the real SQL membership rather than inferring it from health.
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(200));
        do
        {
            var entries = await _database.Membership(_id, deadline.Token);
            if (predicate(entries))
            {
                return entries;
            }
        }
        while (await timer.WaitForNextTickAsync(deadline.Token));

        throw new TimeoutException("SQL membership did not converge.");
    }

    public Task DumpLogs() => _logs.Dump(_nodes, Console.Out);

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }

        await _network.DisposeAsync();
    }

    static ChronicleConnectionString ConnectTo(string endpoints) => new ChronicleConnectionString($"chronicle://{endpoints}/?skipTlsValidation=true")
        .WithCredentials(ChronicleConnectionString.DevelopmentClient, ChronicleConnectionString.DevelopmentClientSecret);

    string Endpoint(int index) => $"{_nodes[index].Hostname}:{_ports[index]}";

    async Task StartNodes(CancellationToken token)
    {
        _ports.Clear();
        if (stablePorts)
        {
            _ports.AddRange(Enumerable.Range(0, 3).Select(_ => StableHostPorts.Next()));
        }

        _nodes.AddRange(Enumerable.Range(0, 3).Select(index => BuildNode(index, _image)));
        try
        {
            // The first node creates the schema and membership table alone; the others join once it is up,
            // so three silos do not all hit a cold database at the same moment.
            await _nodes[0].StartAsync(token);
            await Task.WhenAll(_nodes.Skip(1).Select(node => node.StartAsync(token)));
            await WaitForMembership(entries => entries.Count(entry => entry.Status == (int)SiloStatus.Active) == 3, TimeSpan.FromMinutes(1));
            if (!stablePorts)
            {
                // Cache the mappings while the nodes are running so stopped nodes can still be addressed.
                _ports.AddRange(_nodes.Select(node => (int)node.GetMappedPublicPort(35000)));
            }
        }
        catch
        {
            // A cluster that never becomes ready says why only in its node logs; reading them must not replace the failure.
            try
            {
                await DumpLogs();
            }
            catch (Exception dumpFailure)
            {
                Console.WriteLine($"Node logs unavailable: {dumpFailure.Message}");
            }

            throw;
        }
    }

    async Task<bool> IsTransientStartupFailure()
    {
        foreach (var node in _nodes)
        {
            try
            {
                if (node.State != TestcontainersStates.Exited || await node.GetExitCodeAsync() != 70)
                {
                    continue;
                }

                if (await _logs.Contains(node, "Connection Timeout Expired"))
                {
                    return true;
                }
            }
            catch (Exception inspectionFailure)
            {
                // Not being able to inspect a node means the failure is not recognized as transient.
                Console.WriteLine($"Node {node.Name} could not be inspected for a transient start failure: {inspectionFailure.Message}");
            }
        }

        return false;
    }

    IContainer BuildNode(int index, string nodeImage)
    {
        var builder = new ContainerBuilder(nodeImage)
            .WithHostname($"sql-node-{index}")
            .WithCreateParameterModifier(parameters => parameters.StopTimeout = TimeSpan.FromSeconds(90))
            .WithNetwork(_network);

        // Only restarts and replacements need to keep the same client endpoint.
        builder = stablePorts ? builder.WithPortBinding(_ports[index], 35000) : builder.WithPortBinding(35000, true);

        // Resolve the address inside each container; AdvertisedIP accepts an IP literal, not a DNS name.
        return builder
            .WithEntrypoint(
                "/usr/bin/tini",
                "--",
                "/bin/bash",
                "-c",
                "export Cratis__Chronicle__Clustering__AdvertisedIP=$(hostname -i); exec /app/entrypoint.sh")
            .WithEnvironment("DOTNET_ENVIRONMENT", "Development")
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
            .WithEnvironment("Cratis__Chronicle__Storage__Type", postgres ? "PostgreSql" : "MsSql")
            .WithEnvironment("Cratis__Chronicle__Storage__ConnectionDetails", _database.KernelConnection)
            .WithEnvironment("Cratis__Chronicle__Clustering__Type", "Sql")
            .WithEnvironment("Cratis__Chronicle__Clustering__ClusterId", _id)
            .WithEnvironment("Cratis__Chronicle__Clustering__ServiceId", _id)

            // A delivery that times out while its silo is being killed keeps its partition fenced until the abandoned
            // delivery hold expires: the client may still be handling it and the kernel cannot ask a dead silo. The default
            // hold is five minutes, longer than these specifications wait for the observer; a shorter one lets them verify
            // what they are about - that stored events reach the observer promptly - instead of the fence's duration.
            .WithEnvironment("Cratis__Chronicle__Observers__AbandonedDeliveryHold", "20")
            .WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(
                new HttpsHealthWait(35000), options => options.WithRetries(300).WithInterval(TimeSpan.FromSeconds(1))))
            .Build();
    }
}
