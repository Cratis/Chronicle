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
                Replay = (Contracts.Sinks.ExternalServiceReplay)(int)definition.ExternalService.Replay,
                Then = [.. (definition.ExternalService.Then ?? []).Select(_ => new Contracts.Sinks.ExternalServiceSinkTarget { Service = _.Service, Upsert = _.Upsert, Remove = _.Remove, Read = _.Read })]
            };
        }

        return new()
        {
            ConfigurationId = definition.Configuration,
            TypeId = TypeIdOf(definition),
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
                (ExternalServiceReplay)(int)target.Replay,
                (target.Then ?? [])
                    .Select(_ => new ExternalServiceSinkTarget(_.Service, _.Upsert, string.IsNullOrWhiteSpace(_.Remove) ? null : _.Remove, string.IsNullOrWhiteSpace(_.Read) ? null : _.Read))
                    .ToArray());
        }

        var type = TypeIdOf(contract, eventSequence is not null, externalService is not null);
        return new(new SinkConfigurationId(contract.ConfigurationId), type, configuration, externalService)
        {
            Name = string.IsNullOrWhiteSpace(contract.Name) ? SinkName.Default : contract.Name.Trim()
        };
    }

    static SinkTypeId TypeIdOf(SinkDefinition definition)
    {
        if (definition.EventSequence is not null) return WellKnownSinkTypes.EventSequence;
        if (definition.ExternalService is not null) return WellKnownSinkTypes.ExternalService;
        return definition.Type;
    }

    static SinkTypeId TypeIdOf(Contracts.Sinks.SinkDefinition contract, bool hasEventSequence, bool hasExternalService)
    {
        if (hasEventSequence) return WellKnownSinkTypes.EventSequence;
        if (hasExternalService) return WellKnownSinkTypes.ExternalService;
        return contract.TypeId;
    }
}
