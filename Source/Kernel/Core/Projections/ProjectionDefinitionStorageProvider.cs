// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Projections;
using Microsoft.Extensions.Options;
using Orleans.Storage;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IGrainStorage"/> for handling projection state storage.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ProjectionDefinitionStorageProvider"/> class.
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
/// <param name="timeProvider">The clock for first-registration metadata.</param>
/// <param name="provenance">The database provenance coordinator.</param>
/// <param name="options"><see cref="IOptions{ChronicleOptions}"/> for accessing Chronicle configuration.</param>
public class ProjectionDefinitionStorageProvider(IStorage storage, TimeProvider timeProvider, IReadModelSinkProvenance provenance, IOptions<ChronicleOptions> options) : IGrainStorage
{
    /// <summary>
    /// The longest a registration waits for the stored definition before taking the normal write.
    /// </summary>
    internal static readonly TimeSpan LookupBudget = TimeSpan.FromSeconds(2);

    readonly ConcurrentDictionary<(EventStoreName EventStore, ProjectionId Projection), ProjectionDefinitionDigest> _lastRecordedDigests = new();

    /// <summary>
    /// Projections whose last write attempt failed. The outcome is unknown until a guarded write completes, so the skip stays off for them.
    /// </summary>
    readonly ConcurrentDictionary<(EventStoreName EventStore, ProjectionId Projection), byte> _unverified = new();

    /// <summary>
    /// Initializes a provider using the system clock.
    /// </summary>
    /// <param name="storage">The storage.</param>
    public ProjectionDefinitionStorageProvider(IStorage storage) : this(storage, TimeProvider.System, new ReadModelSinkProvenance(storage))
    {
    }

    /// <summary>
    /// Initializes a provider with the default options, which keep the unchanged-definition skip off.
    /// </summary>
    /// <param name="storage">The storage.</param>
    /// <param name="timeProvider">The clock for first-registration metadata.</param>
    /// <param name="provenance">The database provenance coordinator.</param>
    public ProjectionDefinitionStorageProvider(IStorage storage, TimeProvider timeProvider, IReadModelSinkProvenance provenance)
        : this(storage, timeProvider, provenance, Options.Create(new ChronicleOptions()))
    {
    }

    /// <inheritdoc/>
    public async Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var projectionKey = ProjectionKey.Parse(grainId.Key.ToString());
        var eventStore = storage.GetEventStore(projectionKey.EventStore);
        await provenance.Preserve(projectionKey.EventStore);
        await (options.Value.Registration.ClaimBasedRetirement
            ? eventStore.Projections.DeleteWithRegistrant(projectionKey.ProjectionId)
            : eventStore.Projections.Delete(projectionKey.ProjectionId));
    }

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ProjectionDefinition>)!;
        var projectionKey = ProjectionKey.Parse(grainId.Key.ToString()!);
        var eventStore = storage.GetEventStore(projectionKey.EventStore);

        if (!await eventStore.Projections.Has(projectionKey.ProjectionId)) return;
        actualGrainState.State = await eventStore.Projections.Get(projectionKey.ProjectionId);
    }

    /// <inheritdoc/>
    public async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ProjectionDefinition>)!;
        var projectionKey = ProjectionKey.Parse(grainId.Key.ToString()!);
        if (projectionKey.ProjectionId.IsPreview)
        {
            return;
        }
        var eventStore = storage.GetEventStore(projectionKey.EventStore);
        var definition = actualGrainState.State!;
        var restricted = definition.UsesUnsupportedEventSequence();

        if (!options.Value.Features.SkipUnchangedProjectionDefinitionWrites)
        {
            await ReadModelProducerWriteGuard.Ensure(provenance, projectionKey.EventStore, restricted);
            await RecordHistory(eventStore, projectionKey, definition);
            await eventStore.Projections.Save(definition);
            return;
        }

        var key = (projectionKey.EventStore, projectionKey.ProjectionId);
        try
        {
            // One read per attempt of the stored document is the only proof of equality; the grain state is never trusted.
            // A missing document, a difference or a failed read all take the normal path. Only the replacement is skipped.
            var unchanged = !_unverified.ContainsKey(key) && await StoredEquals(eventStore, definition);
            if (unchanged)
            {
                ReadModelProducerWriteGuard.Refuse(restricted);
            }
            else
            {
                await ReadModelProducerWriteGuard.Ensure(provenance, projectionKey.EventStore, restricted);
            }

            await RecordHistory(eventStore, projectionKey, definition);

            if (!unchanged)
            {
                await eventStore.Projections.Save(definition);
            }

            _unverified.TryRemove(key, out _);
        }
        catch (Exception)
        {
            _unverified[key] = 0;
            throw;
        }
    }

    static async Task<bool> StoredEquals(IEventStoreStorage eventStore, ProjectionDefinition definition)
    {
        try
        {
            // The caller's wait is bounded here, whatever the driver does with cancellation. An abandoned lookup is observed.
            var lookup = eventStore.Projections.FindOrDefault(definition.Identifier);
            _ = lookup.ContinueWith(_ => _.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            var stored = await lookup.WaitAsync(LookupBudget);
            return stored is not null && ProjectionDefinitionEquality.AreIdentical(stored, definition);
        }
        catch (Exception)
        {
            return false;
        }
    }

    async Task RecordHistory(IEventStoreStorage eventStore, ProjectionKey projectionKey, ProjectionDefinition definition)
    {
        var cacheKey = (projectionKey.EventStore, projectionKey.ProjectionId);
        var digest = ProjectionFactory.DefinitionDigestFor(definition);

        // Registration is warm: every client connect re-registers every projection. An unchanged digest
        // needs no history round trip. A cache miss or race falls back to the storage unique-key dedup.
        if (!_lastRecordedDigests.TryGetValue(cacheKey, out var lastDigest) || lastDigest != digest)
        {
            await eventStore.ProjectionDefinitionHistory.Record(new ProjectionDefinitionHistoryEntry(
                definition.Identifier,
                digest,
                ProjectionFactory.DefinitionDigestAlgorithm,
                definition.Version,
                timeProvider.GetUtcNow(),
                definition));
            _lastRecordedDigests[cacheKey] = digest;
        }
    }
}
