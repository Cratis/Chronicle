// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Orleans.Providers;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IReadModel"/>.
/// </summary>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.ReadModels)]
public class ReadModel : Grain<ReadModelDefinition>, IReadModel
{
    /// <inheritdoc/>
    public async Task SetDefinition(ReadModelDefinition definition)
    {
        definition.Sink.EnsureReadModelSupported();
        definition = ReadModelDefinitions.RefinedAgainst(State, definition);
        if (ReadModelDefinitions.AreEqual(State, definition))
        {
            return;
        }

        var previous = State;
        State = definition;
        try
        {
            await WriteStateAsync();
        }
        catch
        {
            // An unsuccessful write must not turn a retry into an unchanged-definition no-op.
            State = previous;
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<ReadModelDefinition> GetDefinition() => Task.FromResult(State);
}
