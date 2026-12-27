// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.Providers;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModelReplayManager"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> for the read model and the sink holding its revert containers.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ReadModelReplayManager)]
public class ReadModelReplayManager(IStorage storage) : Grain<ReadModelReplayManagerState>, IReadModelReplayManager
{
    /// <inheritdoc/>
    public async Task Replayed(ObserverId observerId, ReplayContext context)
    {
        var occurrence = new ReadModelOccurrence(
            observerId,
            context.Started,
            context.Type,
            context.ContainerName,
            context.RevertContainerName);

        // Ending a replay is tried again when it failed after this. Still written, since the earlier write can be what failed.
        // Compared on the container alone: two entries for the same one would make retention remove the version it keeps.
        // A replay that produced nothing, or that another server promoted under its own name, left nothing to keep or remove.
        if (!State.Occurrences.Any(_ => _.RevertContainerName == occurrence.RevertContainerName) &&
            await PresenceOf(occurrence, await GetReadModel()) != ContainerPresence.Missing)
        {
            State.Occurrences.Add(occurrence);
            State.NewOccurrences.Add(occurrence);
        }

        await WriteStateAsync();
    }

    /// <inheritdoc/>
    public Task<IEnumerable<ReadModelOccurrence>> GetOccurrences() => Task.FromResult(State.Occurrences.AsEnumerable());

    /// <inheritdoc/>
    public async Task ApplyRetentionPolicy(int versionsToKeep)
    {
        versionsToKeep = Math.Max(0, versionsToKeep);
        if (State.Occurrences.Count <= versionsToKeep)
        {
            return;
        }

        var retainedOccurrences = await NewestWithContainer(versionsToKeep);

        var removedOccurrences = State.Occurrences.Except(retainedOccurrences).ToArray();
        State.Occurrences = retainedOccurrences;
        foreach (var occurrence in removedOccurrences)
        {
            State.RemovedOccurrences.Add(occurrence);
        }

        await WriteStateAsync();
    }

    /// <summary>
    /// Get the newest occurrences to keep, passing over those that have no container.
    /// </summary>
    /// <param name="count">How many to keep.</param>
    /// <returns>The occurrences to keep, newest first.</returns>
    /// <remarks>
    /// Earlier releases recorded replays that left no container. Counting those would remove a version that still can be reverted to.
    /// </remarks>
    async Task<List<ReadModelOccurrence>> NewestWithContainer(int count)
    {
        var newest = new List<ReadModelOccurrence>();
        if (count == 0)
        {
            return newest;
        }

        var readModel = await GetReadModel();
        foreach (var occurrence in State.Occurrences.OrderByDescending(_ => _.Occurred))
        {
            if (await PresenceOf(occurrence, readModel) == ContainerPresence.Missing)
            {
                continue;
            }

            newest.Add(occurrence);
            if (newest.Count == count)
            {
                break;
            }
        }

        return newest;
    }

    Task<ReadModelDefinition> GetReadModel()
    {
        var key = GetKey();
        return storage.GetEventStore(key.EventStore).ReadModels.Get(key.ReadModel);
    }

    Task<ContainerPresence> PresenceOf(ReadModelOccurrence occurrence, ReadModelDefinition readModel)
    {
        var key = GetKey();
        return RevertContainers.PresenceOf(storage, key.EventStore, key.Namespace, readModel, occurrence.RevertContainerName);
    }

    ReadModelReplayManagerGrainKey GetKey() => ReadModelReplayManagerGrainKey.Parse(this.GetPrimaryKeyString());
}
