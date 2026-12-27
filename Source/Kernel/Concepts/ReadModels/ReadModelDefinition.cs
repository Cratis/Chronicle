// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Concepts.Targets;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Concepts.ReadModels;

/// <summary>
/// Represents the model used by a projection to project to.
/// </summary>
/// <param name="Identifier">Unique identifier of the model.</param>
/// <param name="ContainerName">Container name of the read model (collection, table, etc.).</param>
/// <param name="DisplayName">Display name of the model.</param>
/// <param name="Owner">The owner of the read model.</param>
/// <param name="Source">The source of the read model.</param>
/// <param name="ObserverType">The type of owner for the read model.</param>
/// <param name="ObserverIdentifier">The observer identifier for the read model.</param>
/// <param name="Sink">The <see cref="SinkDefinition"/> defining where to store the read model.</param>
/// <param name="Schemas">The <see cref="JsonSchema"/> for the model.</param>
/// <param name="Indexes">The indexes defined for the model.</param>
[GenerateSerializer]
[Alias(nameof(ReadModelDefinition))]
public record ReadModelDefinition(
    ReadModelIdentifier Identifier,
    ReadModelContainerName ContainerName,
    ReadModelDisplayName DisplayName,
    ReadModelOwner Owner,
    ReadModelSource Source,
    ReadModelObserverType ObserverType,
    ReadModelObserverIdentifier ObserverIdentifier,
    SinkDefinition Sink,
    IDictionary<ReadModelGeneration, JsonSchema> Schemas,
    IReadOnlyCollection<IndexDefinition> Indexes) : IHaveTargetSchema
{
    /// <summary>
    /// Gets how the read model stores times of day.
    /// </summary>
    [Id(10)]
    public TimeOfDayFormat TimesOfDay { get; init; } = TimeOfDayFormat.Date;

    /// <summary>
    /// Gets the latest generation of the read model.
    /// </summary>
    public ReadModelGeneration LatestGeneration => Schemas.Keys.Max() ?? ReadModelGeneration.Unspecified;

    /// <inheritdoc/>
    public JsonSchema GetTargetSchema() => GetSchemaForLatestGeneration();

    /// <summary>
    /// Gets the schema for the latest generation of the read model.
    /// </summary>
    /// <returns>The <see cref="JsonSchema"/> for the latest generation.</returns>
    /// <exception cref="MissingSchemaForReadModel">Thrown when the read model does not have a schema defined for the latest generation.</exception>
    public JsonSchema GetSchemaForLatestGeneration()
    {
        if (Schemas.Count == 0)
        {
            throw new MissingSchemaForReadModel(ContainerName);
        }

        var latestGeneration = Schemas.Keys.Max()!;
        return Schemas[latestGeneration];
    }
}
