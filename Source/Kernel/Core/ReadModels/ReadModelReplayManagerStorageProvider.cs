// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.Storage;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IGrainStorage"/> for handling read model replay manager state storage.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
public class ReadModelReplayManagerStorageProvider(IStorage storage) : IGrainStorage
{
    /// <inheritdoc/>
    public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ReadModelReplayManagerState>)!;
        var key = ReadModelReplayManagerGrainKey.Parse(grainId.Key.ToString()!);
        var namespaceStorage = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace);

        actualGrainState.State!.Occurrences = (await namespaceStorage.ReplayedReadModels.GetOccurrences(key.ReadModel)).ToList();
    }

    /// <inheritdoc/>
    public async Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ReadModelReplayManagerState>)!;

        var key = ReadModelReplayManagerGrainKey.Parse(grainId.Key.ToString()!);
        var eventStoreStorage = storage.GetEventStore(key.EventStore);
        var namespaceStorage = eventStoreStorage.GetNamespace(key.Namespace);

        foreach (var occurrence in actualGrainState.State!.NewOccurrences)
        {
            await namespaceStorage.ReplayedReadModels.Replayed(occurrence);
        }

        if (actualGrainState.State.RemovedOccurrences.Count > 0)
        {
            // Resolve read model definition and sink only when there is anything to remove. A graph is rebuilt in place and has no
            // containers to remove, only the occurrences earlier releases recorded for it.
            var readModelDefinition = await eventStoreStorage.ReadModels.Get(key.ReadModel);
            var sink = SinkConfigurationRules.IsGraph(readModelDefinition.Sink.Type) ? null : await namespaceStorage.Sinks.GetFor(readModelDefinition);

            // A container kept from an earlier replay can since have become the live container of this or another
            // read model. The names are read now rather than when the replay began, and compared ignoring case
            // because a sink can treat names that differ only in casing as the same container.
            var liveContainers = (await eventStoreStorage.ReadModels.GetAll())
                .Select(definition => definition.ContainerName.Value)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var occurrence in actualGrainState.State.RemovedOccurrences.ToArray())
            {
                if (sink is not null && !liveContainers.Contains(occurrence.RevertContainerName.Value))
                {
                    await sink.Remove(occurrence.RevertContainerName);
                }

                await namespaceStorage.ReplayedReadModels.Remove(occurrence);

                // Forgotten one by one: if a later one fails, the retry must not come back for this one, whose
                // container may be protected now and no longer be by then.
                actualGrainState.State.RemovedOccurrences.Remove(occurrence);
            }
        }

        actualGrainState.State.NewOccurrences.Clear();
    }
}
