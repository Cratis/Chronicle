// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Services.Sinks;

namespace Cratis.Chronicle.Services.ReadModels;

/// <summary>
/// Converter methods for <see cref="ReadModelDefinition"/>.
/// </summary>
internal static class ReadModelDefinitionConverters
{
    /// <summary>
    /// Converts a <see cref="ReadModelDefinition"/> to a <see cref="Contracts.ReadModels.ReadModelDefinition"/>.
    /// </summary>
    /// <param name="definition">The <see cref="ReadModelDefinition"/> to convert.</param>
    /// <returns>The converted <see cref="Contracts.ReadModels.ReadModelDefinition"/>.</returns>
    public static Contracts.ReadModels.ReadModelDefinition ToContract(this ReadModelDefinition definition)
    {
        var latestGeneration = definition.LatestGeneration;
        var latestSchema = definition.GetSchemaForLatestGeneration();
        return new()
        {
            Type = new Contracts.ReadModels.ReadModelType
            {
                Identifier = definition.Identifier,
                Generation = latestGeneration.Value
            },
            ContainerName = definition.ContainerName,
            DisplayName = definition.DisplayName,
            Sink = definition.Sink.ToContract(),
            Schema = latestSchema.ToJson(),
            Indexes = definition.Indexes.Select(index => new Contracts.ReadModels.IndexDefinition
            {
                PropertyPath = index.Properties[0].Path,
                Properties = [.. index.Properties.Select(property => new Contracts.ReadModels.IndexProperty { Path = property.Path, Descending = property.Descending })]
            }).ToList(),
            ObserverType = (Contracts.ReadModels.ReadModelObserverType)(int)definition.ObserverType,
            ObserverIdentifier = definition.ObserverIdentifier,
            Owner = (Contracts.ReadModels.ReadModelOwner)(int)definition.Owner,
            Source = (Contracts.ReadModels.ReadModelSource)(int)definition.Source,
            TimesOfDay = (Contracts.ReadModels.TimeOfDayFormat)(int)definition.TimesOfDay
        };
    }

    /// <summary>
    /// Converts a <see cref="Contracts.ReadModels.ReadModelDefinition"/> to a <see cref="ReadModelDefinition"/>.
    /// </summary>
    /// <param name="contract">The <see cref="Contracts.ReadModels.ReadModelDefinition"/> to convert.</param>
    /// <param name="owner">The owner of the read model.</param>
    /// <param name="source">The source of the read model.</param>
    /// <returns>The converted <see cref="ReadModelDefinition"/>.</returns>
    public static ReadModelDefinition ToChronicle(this Contracts.ReadModels.ReadModelDefinition contract, Contracts.ReadModels.ReadModelOwner owner, Contracts.ReadModels.ReadModelSource source)
    {
        var schema = JsonSchema.FromJson(contract.Schema);
        var indexes = contract.Indexes
            .Select(ReadModelIndexUpdates.Convert)
            .ToArray();

        return new(
            contract.Type.Identifier,
            contract.ContainerName,
            contract.DisplayName,
            (ReadModelOwner)(int)owner,
            (ReadModelSource)(int)source,
            (ReadModelObserverType)(int)contract.ObserverType,
            contract.ObserverIdentifier,
            contract.Sink.ToChronicle(),
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { (ReadModelGeneration)contract.Type.Generation, schema }
            },
            indexes)
        {
            TimesOfDay = (TimeOfDayFormat)(int)contract.TimesOfDay
        };
    }
}
