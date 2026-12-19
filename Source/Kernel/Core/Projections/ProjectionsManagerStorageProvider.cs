// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;
using Orleans.Storage;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IGrainStorage"/> for handling projections manager state storage.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
public class ProjectionsManagerStorageProvider(IStorage storage) : IGrainStorage
{
    /// <inheritdoc/>
    public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ProjectionsManagerState>)!;
        var eventStore = storage.GetEventStore(grainId.Key.ToString()!);
        var projections = (await eventStore.Projections.GetAll()).ToArray();
        var loaded = projections.Select(definition => definition.Identifier).ToHashSet();
        var registrants = await eventStore.Projections.GetRegistrants();
        actualGrainState.State!.Projections = projections;
        actualGrainState.State.Registrants = registrants
            .Where(registrant => loaded.Contains(registrant.Key))
            .ToDictionary(registrant => registrant.Key.Value, registrant => registrant.Value);
    }

    /// <inheritdoc/>
    public Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;
}
