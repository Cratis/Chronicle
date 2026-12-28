// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Services.Sinks;

/// <summary>
/// Converter methods for <see cref="SinkDefinition"/>.
/// </summary>
internal static class SinkDefinitionConverters
{
    /// <summary>
    /// Convert to contract version of <see cref="SinkDefinition"/>.
    /// </summary>
    /// <param name="definition"><see cref="SinkDefinition"/> to convert.</param>
    /// <returns>Converted contract version.</returns>
    public static Contracts.Sinks.SinkDefinition ToContract(this SinkDefinition definition)
    {
        Contracts.Sinks.EventSequenceSinkConfiguration? eventSequence = null;
        if (definition.EventSequence is not null)
        {
            eventSequence = new()
            {
                EventType = new()
                {
                    Id = definition.EventSequence.EventType.Id,
                    Generation = definition.EventSequence.EventType.Generation,
                    Tombstone = definition.EventSequence.EventType.Tombstone
                },
                EventSequence = definition.EventSequence.Destination,
                IsPublic = definition.EventSequence.IsPublic
            };
        }

        Contracts.Sinks.ExternalServiceSinkConfiguration? externalService = null;
        if (definition.ExternalService is not null)
        {
            externalService = new()
            {
                Service = definition.ExternalService.Service,
                Upsert = definition.ExternalService.Upsert,
                Remove = definition.ExternalService.Remove,
                Read = definition.ExternalService.Read,
                Replay = (Contracts.Sinks.ExternalServiceReplay)(int)definition.ExternalService.Replay
            };
        }

        return new()
        {
            ConfigurationId = definition.Configuration,
            TypeId = definition.EventSequence is not null ? WellKnownSinkTypes.EventSequence : definition.ExternalService is not null ? WellKnownSinkTypes.ExternalService : definition.Type,
            Name = definition.Name?.Value ?? string.Empty,
            EventSequence = eventSequence,
            ExternalService = externalService
        };
    }

    /// <summary>
    /// Convert to Chronicle version of <see cref="SinkDefinition"/>.
    /// </summary>
    /// <param name="contract"><see cref="Contracts.Sinks.SinkDefinition"/> to convert.</param>
    /// <returns>Converted Chronicle version.</returns>
    public static SinkDefinition ToChronicle(this Contracts.Sinks.SinkDefinition contract)
    {
        var eventSequence = contract.EventSequence;
        EventSequenceSinkConfiguration? configuration = null;
        if (eventSequence is not null)
        {
            configuration = new(
                new(eventSequence.EventType.Id, eventSequence.EventType.Generation, eventSequence.EventType.Tombstone),
                eventSequence.EventSequence is null ? null : new(eventSequence.EventSequence),
                eventSequence.IsPublic);
        }

        ExternalServiceSinkConfiguration? externalService = null;
        if (contract.ExternalService is { } target)
        {
            externalService = new(
                target.Service,
                target.Upsert,
                string.IsNullOrWhiteSpace(target.Remove) ? null : target.Remove,
                string.IsNullOrWhiteSpace(target.Read) ? null : target.Read,
                (ExternalServiceReplay)(int)target.Replay);
        }

        var type = eventSequence is not null ? WellKnownSinkTypes.EventSequence : externalService is not null ? WellKnownSinkTypes.ExternalService : contract.TypeId;
        return new(new SinkConfigurationId(contract.ConfigurationId), type, configuration, externalService)
        {
            Name = string.IsNullOrWhiteSpace(contract.Name) ? SinkName.Default : contract.Name.Trim()
        };
    }
}
