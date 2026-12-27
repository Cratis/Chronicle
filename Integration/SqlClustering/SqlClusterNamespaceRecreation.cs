// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Integration.SqlClustering;

/// <summary>
/// Exercises namespace recreation using a different silo for removal and the first storage read after removal.
/// </summary>
/// <param name="postgres">Whether to run the cluster on PostgreSQL instead of SQL Server.</param>
public abstract class SqlClusterNamespaceRecreation(bool postgres) : Specification
{
    const int SiloCount = 3;
    const int RoundCount = 6;

    readonly SqlCluster _cluster = new(postgres, stablePorts: true);
    readonly ChronicleClient[] _clients = new ChronicleClient[SiloCount];
    readonly string _storeName = $"ns-recreate-{Guid.NewGuid():N}"[..25];
    readonly List<NamespaceRecreationRound> _rounds = [];

    async Task Establish()
    {
        await _cluster.Start();
        await _cluster.WaitForMembership(entries => entries.Count(entry => entry.Status == (int)SiloStatus.Active) == SiloCount, TimeSpan.FromMinutes(1));
        for (var silo = 0; silo < SiloCount; silo++)
        {
            var options = new ChronicleOptions(_cluster.ConnectionStringFor(silo)) { ConnectTimeout = 30 };
            options.ExplicitArtifacts.RegisterEventType<NamespaceProtectedValueAppended>();
            _clients[silo] = new(options);
        }
    }

    async Task Because()
    {
        try
        {
            for (var round = 0; round < RoundCount; round++)
            {
                _rounds.Add(await RecreateNamespace(round));
            }
        }
        catch
        {
            await _cluster.DumpLogs();
            throw;
        }

        if (_rounds.Exists(Failed))
        {
            await _cluster.DumpLogs();
        }
    }

    async Task Destroy()
    {
        try
        {
            foreach (var client in _clients)
            {
                client?.Dispose();
            }
        }
        finally
        {
            await _cluster.DisposeAsync();
        }
    }

    /// <summary>
    /// Verifies each recreated namespace started empty and the new event was visible through every silo.
    /// </summary>
    protected void VerifyEveryRoundRecreatedTheNamespaceThroughAnotherSilo()
    {
        var failures = _rounds.Where(Failed).Select(round =>
        {
            var reads = string.Join("; ", round.EventsSeenBySilo.Select(read => $"silo {read.Key}: [{string.Join(", ", read.Value)}]"));
            return $"Round {round.Round}, removed through silo {round.RemovedThrough}, recreated through silo {round.RecreatedThrough}: " +
                $"{round.Failure ?? "no exception"}; started empty: {round.StartedEmpty}; expected value: {round.RecreatedValue}; reads: {reads}";
        }).ToArray();
        Assert.True(failures.Length == 0, string.Join(Environment.NewLine, failures));
    }

    static bool Failed(NamespaceRecreationRound round) =>
        round.Failure is not null || !round.StartedEmpty || round.EventsSeenBySilo.Count != SiloCount ||
        round.EventsSeenBySilo.Values.Any(events => !events.SequenceEqual([(EventSequenceNumber.First.Value, round.RecreatedValue)]));

    static string DescribeFailure(Exception exception)
    {
        var messages = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            messages.Add($"{current.GetType().Name}: {current.Message}");
        }

        return string.Join(" -> ", messages);
    }

    static async Task Append(IEventStore store, string value)
    {
        var result = await store.EventLog.Append("source", new NamespaceProtectedValueAppended(value));
        Assert.True(result.IsSuccess, $"Append failed: {string.Join("; ", result.Errors.Select(error => error.Value))}");
    }

    async Task<NamespaceRecreationRound> RecreateNamespace(int round)
    {
        var name = $"tenant-{round}";
        var remover = (round + 1) % SiloCount;
        var probe = round % SiloCount;
        var stores = new IEventStore[SiloCount];

        // Warm the remover first and the probe last. The gRPC tail read warms storage on the receiving silo,
        // whereas the append can be routed to an event-sequence grain on any silo.
        for (var offset = 0; offset < SiloCount; offset++)
        {
            var silo = (remover + offset) % SiloCount;
            var store = await _clients[silo].GetEventStore(_storeName, name);
            stores[silo] = store;
            if (round == 0)
            {
                await store.EventTypes.Register();
            }

            var original = Guid.NewGuid().ToString("N");
            await Append(store, original);
            var events = await store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
            ((NamespaceProtectedValueAppended)events[^1].Content).Value.ShouldEqual(original);
        }

        await stores[remover].RemoveNamespace(name);

        var value = Guid.NewGuid().ToString("N");
        var startedEmpty = false;
        var eventsBySilo = new Dictionary<int, IReadOnlyList<(ulong SequenceNumber, string Value)>>();
        var step = $"first tail read on silo {probe}";
        string? failure = null;
        try
        {
            // Do not let another silo recreate the database before the probe tests its local cache.
            startedEmpty = (await stores[probe].EventLog.GetTailSequenceNumber()).IsUnavailable;
            step = $"append on silo {probe}";
            await Append(stores[probe], value);

            if (round == RoundCount - 1)
            {
                // The peer that served the original value must be able to read the replacement with no cached key.
                step = $"restart silo {remover} before reading the replacement";
                await RestartReader(remover, stores[remover]);
            }

            for (var silo = 0; silo < SiloCount; silo++)
            {
                step = $"event read on silo {silo}";
                var events = await stores[silo].EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
                eventsBySilo[silo] = events.Select(@event => (@event.Context.SequenceNumber.Value, ((NamespaceProtectedValueAppended)@event.Content).Value)).ToArray();
            }
        }
        catch (Exception exception)
        {
            failure = $"{step}: {DescribeFailure(exception)}";
        }

        return new(round, remover, probe, failure, startedEmpty, value, eventsBySilo);
    }

    async Task RestartReader(int silo, IEventStore store)
    {
        var lifecycle = store.Connection.Lifecycle;
        var previousConnection = lifecycle.ConnectionId;
        var membership = await _cluster.WaitForMembership(entries => entries.Count(entry => entry.Status == (int)SiloStatus.Active) == SiloCount, TimeSpan.FromSeconds(10));
        var before = membership.Single(entry => entry.Address == _cluster.Nodes[silo].IpAddress && entry.Status == (int)SiloStatus.Active);
        await _cluster.Replace(silo, SqlCluster.CurrentImage);
        await _cluster.WaitForMembership(
            entries => entries.Count(entry => entry.Status == (int)SiloStatus.Active) == SiloCount &&
                entries.Any(entry => entry.Address == before.Address && entry.Generation == before.Generation && entry.Status == (int)SiloStatus.Dead),
            TimeSpan.FromSeconds(90));
        await ReadinessWait.Until(
            () => Task.FromResult((lifecycle.ConnectionId, lifecycle.IsConnected)),
            state => state.ConnectionId != previousConnection && state.IsConnected,
            TimeSpan.FromSeconds(60));
    }
}
