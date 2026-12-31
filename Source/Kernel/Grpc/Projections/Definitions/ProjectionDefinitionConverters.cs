// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Services.Sinks;

namespace Cratis.Chronicle.Services.Projections.Definitions;

/// <summary>
/// Converter methods for <see cref="ProjectionDefinition"/>.
/// </summary>
internal static class ProjectionDefinitionConverters
{
    /// <summary>
    /// Convert to contract version of <see cref="ProjectionDefinition"/>.
    /// </summary>
    /// <param name="definition"><see cref="ProjectionDefinition"/> to convert.</param>
    /// <returns>Converted contract version.</returns>
    public static Contracts.Projections.ProjectionDefinition ToContract(this ProjectionDefinition definition)
    {
        return new()
        {
            GenerationDelivery = (Contracts.Observation.EventGenerationDelivery)definition.GenerationDelivery,
            IsVariant = definition.IsVariant,
            EventSequenceId = definition.EventSequenceId,
            Identifier = definition.Identifier,
            ReadModel = definition.ReadModel,
            IsActive = definition.IsActive,
            IsRewindable = definition.IsRewindable,
            InitialModelState = definition.InitialModelState.ToJsonString(),
            From = definition.From.ToDictionary(_ => _.Key.ToContract(), _ => _.Value.ToContract()),
            Join = definition.Join.ToDictionary(_ => _.Key.ToContract(), _ => _.Value.ToContract()),
            Children = definition.Children.ToDictionary(_ => (string)_.Key, _ => _.Value.ToContract()),
            FromEvery = definition.FromDerivatives.Select(_ => _.ToContract()).ToList(),
            All = definition.FromEvery.ToContract(),
            FromEventProperty = definition.FromEventProperty?.ToContract(),
            RemovedWith = definition.RemovedWith.ToDictionary(_ => _.Key.ToContract(), _ => _.Value.ToContract()),
            RemovedWithJoin = definition.RemovedWithJoin.ToDictionary(_ => _.Key.ToContract(), _ => _.Value.ToContract()),
            LastUpdated = definition.LastUpdated,
            Tags = (definition.Tags ?? []).ToList(),
            AutoMap = (Contracts.Projections.AutoMap)definition.AutoMap,
            Nested = (definition.Nested ?? new Dictionary<PropertyPath, ChildrenDefinition>()).ToDictionary(_ => (string)_.Key, _ => _.Value.ToContract()),
            SubscribesToAllEvents = definition.SubscribesToAllEvents,
            NoAutoMapProperties = (definition.NoAutoMapProperties ?? []).Select(_ => (string)_).ToList(),
            Graph = definition.Graph?.ToContract()
        };
    }

    /// <summary>
    /// Convert to Chronicle version of <see cref="ProjectionDefinition"/>.
    /// </summary>
    /// <param name="contract"><see cref="Contracts.Projections.ProjectionDefinition"/> to convert.</param>
    /// <param name="owner"><see cref="ProjectionOwner"/> of the projection.</param>
    /// <returns>Converted Chronicle version.</returns>
    public static ProjectionDefinition ToChronicle(this Contracts.Projections.ProjectionDefinition contract, ProjectionOwner owner)
    {
        return new(
            owner,
            contract.EventSequenceId,
            contract.Identifier,
            contract.ReadModel,
            contract.IsActive,
            contract.IsRewindable,
            (JsonObject)JsonNode.Parse(contract.InitialModelState)! ?? [],
            contract.From.ToDictionary(_ => _.Key.ToChronicle(), _ => _.Value.ToChronicle()),
            contract.Join.ToDictionary(_ => _.Key.ToChronicle(), _ => _.Value.ToChronicle()),
            contract.Children.ToDictionary(_ => new PropertyPath(_.Key), _ => _.Value.ToChronicle()),
            contract.FromEvery.Select(_ => _.ToChronicle()),
            contract.All.ToChronicle(),
            contract.RemovedWith.ToDictionary(_ => _.Key.ToChronicle(), _ => _.Value.ToChronicle()),
            contract.RemovedWithJoin.ToDictionary(_ => _.Key.ToChronicle(), _ => _.Value.ToChronicle()),
            contract.FromEventProperty?.ToChronicle() ?? null!,
            contract.LastUpdated ?? null!,
            Tags: contract.Tags.ToArray(),
            AutoMap: (AutoMap)contract.AutoMap,
            Nested: contract.Nested.ToDictionary(_ => new PropertyPath(_.Key), _ => _.Value.ToChronicle()),
            SubscribesToAllEvents: contract.SubscribesToAllEvents,
            NoAutoMapProperties: contract.NoAutoMapProperties.Select(_ => new PropertyPath(_)).ToList())
        {
            GenerationDelivery = (Concepts.Observation.EventGenerationDelivery)contract.GenerationDelivery,
            IsVariant = contract.IsVariant,
            Graph = contract.Graph?.ToChronicle()
        };
    }
}
