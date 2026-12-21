// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;
using Orleans.Storage;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents an implementation of <see cref="IGrainStorage"/> for handling projections manager state storage.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for accessing underlying storage.</param>
/// <param name="options">The <see cref="ChronicleOptions"/> for registration.</param>
public class ProjectionsManagerStorageProvider(IStorage storage, IOptions<ChronicleOptions> options) : IGrainStorage
{
    /// <inheritdoc/>
    public Task ClearStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task ReadStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState)
    {
        var actualGrainState = (grainState as IGrainState<ProjectionsManagerState>)!;
        var definitions = storage.GetEventStore(grainId.Key.ToString()!).Projections;
        var projections = (await definitions.GetAll()).ToArray();
        if (!options.Value.Registration.ClaimBasedRetirement)
        {
            actualGrainState.State!.Projections = projections;
            actualGrainState.State.Registrants = new Dictionary<string, string>();
            return;
        }

        var loaded = projections.Select(definition => definition.Identifier).ToHashSet();
        var registrants = await definitions.GetRegistrants();
        actualGrainState.State!.Projections = projections;
        actualGrainState.State.Registrants = registrants
            .Where(registrant => loaded.Contains(registrant.Key))
            .ToDictionary(registrant => registrant.Key.Value, registrant => registrant.Value);
    }

    /// <inheritdoc/>
    public Task WriteStateAsync<T>(string stateName, GrainId grainId, IGrainState<T> grainState) => Task.CompletedTask;
}
