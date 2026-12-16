// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Registrations;

namespace Cratis.Chronicle.Chaos;

/// <summary>
/// Proves that each endpoint can serve the isolated store and see a marker written through the other.
/// </summary>
internal static class ClusterBaseline
{
    /// <summary>Writes and verifies a distinct marker through each kernel.</summary>
    /// <param name="runId">The unique run identity.</param>
    /// <param name="firstConnection">The connection targeting only the first kernel.</param>
    /// <param name="secondConnection">The connection targeting only the second kernel.</param>
    /// <param name="cancellation">The setup deadline.</param>
    /// <returns>The marker verification task.</returns>
    internal static async Task Verify(string runId, string firstConnection, string secondConnection, CancellationToken cancellation)
    {
        using var first = Connect(firstConnection);
        using var second = Connect(secondConnection);
        var store = $"topology-{runId}";
        var firstStore = await Open(first, store, cancellation);
        var secondStore = await Open(second, store, cancellation);
        await VerifyMarker(firstStore, secondStore, "kernel-a-marker", cancellation);
        await VerifyMarker(secondStore, firstStore, "kernel-b-marker", cancellation);
    }

    static ChronicleClient Connect(string connection) => new(
        ChronicleOptions.ForShortLivedProcess(connection, RegistrationMode.EventTypesOnly),
        new DefaultClientArtifactsProvider(new ChaosDiscovery("producer")));

    static async Task<IEventStore> Open(ChronicleClient client, string store, CancellationToken cancellation)
    {
        var eventStore = await client.GetEventStore(store).WaitAsync(cancellation);
        var registration = await eventStore.WaitForRegistration().WaitAsync(cancellation);
        if (!registration.IsSuccess) throw new InvalidOperationException("Cluster baseline event type registration failed.");
        return eventStore;
    }

    static async Task VerifyMarker(IEventStore writer, IEventStore reader, string source, CancellationToken cancellation)
    {
        var append = await writer.EventLog.Append(source, new ChaosEvent(source, DateTimeOffset.UtcNow, 1)).WaitAsync(cancellation);
        if (!append.IsSuccess || !await reader.EventLog.HasEventsFor(source).WaitAsync(cancellation))
        {
            throw new InvalidOperationException($"Cluster baseline marker {source} was not written and visible through both kernels.");
        }
    }
}
