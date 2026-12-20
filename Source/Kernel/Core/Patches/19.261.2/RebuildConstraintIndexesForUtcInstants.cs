// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Patching;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventTypes;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patches;

/// <summary>
/// Rebuilds unique constraint indexes that may hold offset-specific date-time keys.
/// </summary>
/// <remarks>
/// Replaying the affected sequences derives each key from the UTC instant. While a constraint is rebuilding,
/// governed appends are refused.
/// </remarks>
/// <param name="storage"><see cref="IStorage"/> for accessing storage.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for getting grains.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
public class RebuildConstraintIndexesForUtcInstants(IStorage storage, IGrainFactory grainFactory, ILogger<RebuildConstraintIndexesForUtcInstants> logger) : ICanApplyPatch
{
    /// <inheritdoc/>
    public SemanticVersion Version => new(19, 261, 2);

    /// <inheritdoc/>
    public async Task Up()
    {
        logger.StartingPatch();

        var refusals = new List<ConstraintReindexRefusal>();
        foreach (var eventStore in await storage.GetEventStores())
        {
            var eventStoreStorage = storage.GetEventStore(eventStore);
            var definitions = await eventStoreStorage.Constraints.GetDefinitions();
            var affected = await DateTimeConstraints(eventStoreStorage.EventTypes, definitions.OfType<UniqueConstraintDefinition>());
            if (affected.Length == 0)
            {
                continue;
            }

            logger.FoundUniqueConstraints(eventStore, affected.Length);
            foreach (var namespaceName in await grainFactory.GetGrain<INamespaces>(eventStore).GetAll())
            {
                await ReindexNamespace(eventStore, namespaceName, affected, refusals);
            }
        }

        if (refusals.Count > 0)
        {
            throw new ConstraintReindexNotAdmitted(refusals);
        }

        logger.PatchCompleted();
    }

    static bool ContainsDateTime(JsonSchema schema, HashSet<string> visited) =>
        visited.Add(schema.GetStructuralKey()) &&
        (IsDateTimeFormat(schema.Format?.TrimEnd('?')) ||
            SchemaChildren(schema).Any(child => ContainsDateTime(child, visited)));

    static bool IsDateTimeFormat(string? format) =>
        string.Equals(format, "date-time", StringComparison.Ordinal) ||
        string.Equals(format, "date-time-offset", StringComparison.Ordinal);

    static IEnumerable<JsonSchema> SchemaChildren(JsonSchema schema)
    {
        yield return schema.ActualTypeSchema;
        if (schema.Item is { } item)
        {
            yield return item;
        }
        if (schema.AdditionalPropertiesSchema is { } additionalProperties)
        {
            yield return additionalProperties;
        }
        foreach (var child in schema.GetFlattenedProperties().Concat(schema.AllOf).Concat(schema.AnyOf).Concat(schema.OneOf))
        {
            yield return child;
        }
    }

    async Task<UniqueConstraintDefinition[]> DateTimeConstraints(IEventTypesStorage eventTypes, IEnumerable<UniqueConstraintDefinition> definitions)
    {
        var affectedEventTypes = new Dictionary<EventTypeId, bool>();
        var affectedDefinitions = new List<UniqueConstraintDefinition>();
        foreach (var definition in definitions)
        {
            foreach (var eventDefinition in definition.EventDefinitions)
            {
                var eventTypeId = eventDefinition.EventTypeId;
                if (!affectedEventTypes.TryGetValue(eventTypeId, out var affected))
                {
                    affectedEventTypes[eventTypeId] = affected = await MayContainDateTime(eventTypes, eventTypeId);
                }

                if (affected)
                {
                    affectedDefinitions.Add(definition);
                    break;
                }
            }
        }

        return [.. affectedDefinitions];
    }

    async Task<bool> MayContainDateTime(IEventTypesStorage eventTypes, EventTypeId eventTypeId)
    {
        try
        {
            var generations = (await eventTypes.GetAllGenerationsForEventType(new EventType(eventTypeId, EventTypeGeneration.First))).ToArray();
            return generations.Length == 0 || generations.Any(_ => _.Schema is null || ContainsDateTime(_.Schema, []));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.CouldNotReadSchema(eventTypeId, exception);
            return true;
        }
    }

    async Task ReindexNamespace(
        EventStoreName eventStore,
        EventStoreNamespaceName namespaceName,
        UniqueConstraintDefinition[] definitions,
        List<ConstraintReindexRefusal> refusals)
    {
        var eventSequences = await grainFactory.GetEventSequences(eventStore, namespaceName).GetEventSequences();
        var jobsManager = grainFactory.GetJobsManager(eventStore, namespaceName);
        foreach (var eventSequenceId in eventSequences.Append(EventSequenceId.Log).Distinct())
        {
            var changes = definitions
                .Where(_ => _.AppliesTo(eventSequenceId))
                .Select(_ => new ConstraintDefinitionChange(_.Name, true, [ConstraintChangeType.IndexedPropertiesChanged]))
                .ToArray();
            if (changes.Length == 0)
            {
                continue;
            }

            logger.RebuildingConstraintIndexes(eventStore, namespaceName, eventSequenceId);
            var result = await jobsManager.StartReindexUnlessCovered(new(eventSequenceId, changes));
            if (result.TryGetError(out var error))
            {
                logger.FailedRebuildingConstraintIndexes(eventStore, namespaceName, eventSequenceId, error);
                refusals.Add(new(eventStore, namespaceName, eventSequenceId, error));
            }
        }
    }
}
