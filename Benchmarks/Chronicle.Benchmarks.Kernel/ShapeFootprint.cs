// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cratis.Arc;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Cratis.Chronicle.Benchmarks.Kernel;

/// <summary>
/// Measures the generation and in-process kernel registration of a synthetic production shape.
/// </summary>
internal static class ShapeFootprint
{
    const string EventStore = "shape";

    /// <summary>
    /// Generates the requested profile and optionally measures it against an in-memory silo.
    /// </summary>
    /// <param name="args">Command line arguments.</param>
    /// <returns>The process exit code.</returns>
    /// <exception cref="ArgumentException">The profile, seed or settle argument is invalid.</exception>
    internal static async Task<int> Run(string[] args)
    {
        var name = ArgumentValue(args, "--shape");
        if (!ShapeProfiles.Names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"--shape needs a profile name ({string.Join(", ", ShapeProfiles.Names)}), got '{name}'", nameof(args));
        }

        var seed = SeedArgument(args);
        var settle = TimeSpan.FromSeconds(ObserverFootprint.IntArgument(args, "--settle", 180));
        try
        {
            var (catalog, contracts, sessions) = await Generate(name, seed);
            if (args.Contains("--generate-only"))
            {
                ReportProcessPeak();
                return 0;
            }

            using var host = await StartHostWithFallback();
            try
            {
                return await Register(host, catalog, contracts, sessions, settle);
            }
            finally
            {
                using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await host.StopAsync(stop.Token).WaitAsync(stop.Token);
            }
        }
        catch (Exception error)
        {
            await Console.Error.WriteLineAsync(error.ToString());
            return 1;
        }
    }

    static string ArgumentValue(string[] args, string option)
    {
        var index = Array.IndexOf(args, option);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : string.Empty;
    }

    static ulong SeedArgument(string[] args)
    {
        if (!args.Contains("--seed"))
        {
            return ShapeEvents.DefaultSeed;
        }

        var argument = ArgumentValue(args, "--seed");
        return ulong.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var seed)
            ? seed
            : throw new ArgumentException($"--seed needs an unsigned 64-bit whole number, got '{argument}'", nameof(args));
    }

    static async Task<(ShapeCatalog Catalog, ShapeContracts Contracts, ShapeSession[] Sessions)> Generate(string name, ulong seed)
    {
        var sampler = new PeakHeapSampler();
        ShapeProfile profile;
        ShapeCatalog catalog;
        ShapeContracts contracts;
        ShapeSession[] sessions;
        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var elapsed = Stopwatch.StartNew();
        long allocated;
        await using (sampler)
        {
            profile = ShapeProfiles.Load(name);
            catalog = ShapeCatalog.Generate(profile);
            contracts = ShapeContracts.Create(catalog, EventStore, WellKnownSinkTypes.InMemory.Value);
            sessions = [.. catalog.Namespaces.Select((ns, index) => contracts.SessionFor(ns, $"shape-{index}", "shape"))];
            elapsed.Stop();
            allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        }

        Console.WriteLine($"shape: {profile.Name} profile-hash {profile.Hash} catalog {catalog.Digest} event-seed {seed} observers-expected {catalog.TotalObservers}");
        Console.WriteLine($"generation: {elapsed.Elapsed.TotalSeconds:F3} s, allocated {allocated} B, sampled peak heap {sampler.PeakBytes} B");
        elapsed.Restart();
        var messages = MeasureMessages(sessions);
        Console.WriteLine($"messages: {messages.Messages} count, {messages.Bytes} B, digest {messages.Digest}, measured in {elapsed.Elapsed.TotalSeconds:F3} s");
        return (catalog, contracts, sessions);
    }

    static ShapeMessageMeasure MeasureMessages(ShapeSession[] sessions)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var count = 0;
        long bytes = 0;
        foreach (var session in sessions)
        {
            var measure = session.Measure();
            count += measure.Messages;
            bytes += measure.Bytes;
            hash.AppendData(Encoding.UTF8.GetBytes($"{session.Namespace}|{measure.Digest}\n"));
        }

        return new ShapeMessageMeasure(count, bytes, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    static async Task<IHost> StartHostWithFallback()
    {
        try
        {
            return await StartHost(keepStartupTask: true);
        }
        catch (Exception error)
        {
            await Console.Error.WriteLineAsync($"startup: kernel startup task enabled failed: {error}; retrying once with it disabled");
            return await StartHost(keepStartupTask: false);
        }
    }

    static async Task<IHost> StartHost(bool keepStartupTask)
    {
        var elapsed = Stopwatch.StartNew();
        using var start = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        // Register Arc's explicit factories before the benchmark host adds convention-based bindings.
        var host = ObserverFootprint.BuildHost(
            idleSeconds: 0,
            collectionAgeSeconds: 0,
            configure: silo => silo.Services.AddCratisArcCore(),
            keepStartupTask: keepStartupTask);
        try
        {
            await host.StartAsync(start.Token).WaitAsync(start.Token);
            Console.WriteLine($"startup: {elapsed.Elapsed.TotalSeconds:F3} s, kernel startup task {(keepStartupTask ? "enabled" : "disabled")}");
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    static async Task<int> Register(IHost host, ShapeCatalog catalog, ShapeContracts contracts, ShapeSession[] sessions, TimeSpan settle)
    {
        var baseline = ObserverFootprint.LiveHeap();
        var services = host.Services.GetRequiredService<IServices>();
        var grainFactory = host.Services.GetRequiredService<IGrainFactory>();
        var subscriber = ShapeSubscriber.Answering();
        var faults = new ConcurrentQueue<string>();
        var clients = sessions.Select(session => new ShapeClient(services, session, subscriber, faults.Enqueue)).ToArray();
        try
        {
            var sampler = new PeakHeapSampler();
            int subscribed;
            await using (sampler)
            {
                var elapsed = Stopwatch.StartNew();
                await Task.WhenAll(clients.Select(client => client.Run()));
                Console.WriteLine($"registration: {elapsed.Elapsed.TotalSeconds:F3} s");
                subscribed = await CountSubscriptions(grainFactory, catalog, contracts, settle);
            }

            var after = ObserverFootprint.LiveHeap();
            var activations = await ObserverFootprint.ActivationsOf<Observer>(grainFactory);
            Console.WriteLine($"live heap: baseline {baseline} B, after {after} B, growth {after - baseline} B, observer activations {activations}");
            Console.WriteLine($"kernel sampled peak heap: {sampler.PeakBytes} B");
            ReportProcessPeak();
            var streamErrors = faults.ToArray();
            Console.WriteLine(streamErrors.Length == 0 ? "faulted streams: 0" : $"faulted streams: {streamErrors.Length}, first error: {streamErrors[0]}");
            return subscribed == catalog.TotalObservers && streamErrors.Length == 0 ? 0 : 1;
        }
        finally
        {
            await Task.WhenAll(clients.Select(client => client.DisposeAsync().AsTask()));
        }
    }

    static async Task<int> CountSubscriptions(IGrainFactory grainFactory, ShapeCatalog catalog, ShapeContracts contracts, TimeSpan settle)
    {
        var counts = new (SubscriptionReadiness Projections, SubscriptionReadiness Reactors, SubscriptionReadiness Reducers)[catalog.Namespaces.Length];
        var elapsed = Stopwatch.StartNew();
        int total;
        int assigned;
        while (true)
        {
            total = 0;
            assigned = 0;
            for (var index = 0; index < counts.Length; index++)
            {
                var ns = catalog.Namespaces[index];
                var projections = await CountSubscribed(grainFactory, contracts.Projections.Select(definition => new ObserverKey(definition.Identifier, EventStore, ns, definition.EventSequenceId)));
                var reactors = await CountSubscribed(grainFactory, contracts.Reactors.Select(definition => new ObserverKey(definition.ReactorId, EventStore, ns, definition.EventSequenceId)));
                var reducers = await CountSubscribed(grainFactory, contracts.Reducers.Select(definition => new ObserverKey(definition.ReducerId, EventStore, ns, definition.EventSequenceId)));
                counts[index] = (projections, reactors, reducers);
                total += projections.Established + reactors.Established + reducers.Established;
                assigned += projections.Assigned + reactors.Assigned + reducers.Assigned;
            }

            var remaining = settle - elapsed.Elapsed;
            if (total == catalog.TotalObservers || remaining <= TimeSpan.Zero)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Min(2, remaining.TotalSeconds)));
        }

        for (var index = 0; index < counts.Length; index++)
        {
            var (projections, reactors, reducers) = counts[index];
            var established = projections.Established + reactors.Established + reducers.Established;
            var namespaceAssigned = projections.Assigned + reactors.Assigned + reducers.Assigned;
            Console.WriteLine($"  {catalog.Namespaces[index]}: {established} established, {namespaceAssigned} assigned (projections {projections.Established}/{contracts.Projections.Length}, reactors {reactors.Established}/{contracts.Reactors.Length}, reducers {reducers.Established}/{contracts.Reducers.Length})");
        }

        Console.WriteLine($"subscribed: {total} of {catalog.TotalObservers} established, {assigned} assigned ({elapsed.Elapsed.TotalSeconds:F3} s to count and settle)");
        return total;
    }

    /// <summary>
    /// Counts the observers whose subscription is established, and those that are only assigned one.
    /// </summary>
    /// <param name="grainFactory">The grain factory used to reach the observers.</param>
    /// <param name="keys">The keys of the observers to count.</param>
    /// <returns>The established and assigned counts.</returns>
    static async Task<SubscriptionReadiness> CountSubscribed(IGrainFactory grainFactory, IEnumerable<ObserverKey> keys)
    {
        var established = 0;
        var assigned = 0;
        foreach (var batch in keys.Chunk(100))
        {
            var states = await Task.WhenAll(batch.Select(async key =>
            {
                var observer = grainFactory.GetGrain<IObserver>(key);
                return (Established: await observer.IsSubscriptionEstablished(), Assigned: await observer.IsSubscribed());
            }));
            established += states.Count(state => state.Established);
            assigned += states.Count(state => state.Assigned);
        }

        return new(established, assigned);
    }

    static void ReportProcessPeak()
    {
        using var process = Process.GetCurrentProcess();
        if (process.PeakWorkingSet64 > 0)
        {
            Console.WriteLine($"process peak working set: {process.PeakWorkingSet64} B");
        }
    }
}
