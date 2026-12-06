// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Reads registered definitions directly from the event store's authoritative storage.
/// </summary>
/// <param name="serviceProvider">The provider used to resolve storage at call time, avoiding a construction cycle.</param>
/// <param name="eventStore">The event store this sink belongs to.</param>
internal sealed class RegisteredReadModels(IServiceProvider serviceProvider, EventStoreName eventStore) : IRegisteredReadModels
{
    /// <inheritdoc/>
    public Task<IEnumerable<ReadModelDefinition>> GetAll() =>
        serviceProvider.GetRequiredService<IStorage>().GetEventStore(eventStore).ReadModels.GetAll();
}
