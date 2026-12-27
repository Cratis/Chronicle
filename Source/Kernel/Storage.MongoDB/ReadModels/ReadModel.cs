// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents a read model.
/// </summary>
/// <param name="Id">The unique identifier of the read model.</param>
/// <param name="ContainerName">The storage container name of the read model (collection, table, etc.).</param>
/// <param name="DisplayName">The display name of the read model.</param>
/// <param name="Owner">The owner of the read model.</param>
/// <param name="Source">The source of the read model.</param>
/// <param name="ObserverType">The type of owner for the read model.</param>
/// <param name="ObserverIdentifier">The observer identifier for the read model.</param>
/// <param name="Sink">The sink definition for the read model.</param>
/// <param name="Schemas">The schemas per generation of the read model.</param>
/// <param name="Indexes">The property paths of the indexes defined for the read model.</param>
public record ReadModel(
    ReadModelIdentifier Id,
    ReadModelContainerName ContainerName,
    ReadModelDisplayName DisplayName,
    ReadModelOwner Owner,
    ReadModelSource Source,
    ReadModelObserverType ObserverType,
    ReadModelObserverIdentifier ObserverIdentifier,
    SinkDefinition Sink,
    IDictionary<string, BsonDocument> Schemas,
    IEnumerable<string> Indexes)
{
    /// <summary>
    /// Gets the ordered index definitions, absent on definitions written by older kernels.
    /// </summary>
    public BsonArray IndexDefinitions { get; init; } = [];

    /// <summary>
    /// Gets how the read model stores times of day.
    /// </summary>
    public TimeOfDayFormat TimesOfDay { get; init; } = TimeOfDayFormat.Date;
}
