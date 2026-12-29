// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.Sql.EventStores.ReadModels;

/// <summary>
/// Converter methods for working with <see cref="Concepts.ReadModels.ReadModelDefinition"/> converting to and from SQL representations.
/// </summary>
public static class ReadModelDefinitionConverters
{
    static readonly JsonSerializerOptions _externalServiceJsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Convert to a <see cref="ReadModelDefinition">SQL</see> representation.
    /// </summary>
    /// <param name="definition"><see cref="Concepts.ReadModels.ReadModelDefinition"/> to convert.</param>
    /// <returns>Converted <see cref="ReadModelDefinition"/>.</returns>
    public static ReadModelDefinition ToSql(this Concepts.ReadModels.ReadModelDefinition definition) =>
        new()
        {
            Id = definition.Identifier,
            Name = definition.ContainerName,
            Owner = definition.Owner,
            Source = definition.Source,
            ObserverType = definition.ObserverType,
            ObserverIdentifier = definition.ObserverIdentifier,
            DisplayName = definition.DisplayName,
            SinkType = definition.Sink.Type,
            SinkConfigurationId = definition.Sink.Configuration,
            SinkName = definition.Sink.Name?.Value ?? string.Empty,
            SinkExternalServiceJson = definition.Sink.ExternalService is null ? string.Empty : JsonSerializer.Serialize(ToTarget(definition.Sink.ExternalService), _externalServiceJsonOptions),
            IndexesJson = ReadModelIndexesJson.Serialize(definition.Indexes),
            Schemas = definition.Schemas.ToDictionary(kvp => (uint)kvp.Key, kvp => kvp.Value.ToJson())
        };

    /// <summary>
    /// Convert to <see cref="Concepts.ReadModels.ReadModelDefinition"/> from <see cref="ReadModelDefinition"/>.
    /// </summary>
    /// <param name="schema"><see cref="ReadModelDefinition"/> to convert from.</param>
    /// <returns>Converted <see cref="Concepts.ReadModels.ReadModelDefinition"/>.</returns>
    public static Concepts.ReadModels.ReadModelDefinition ToKernel(this ReadModelDefinition schema) =>
        new(
            schema.Id,
            schema.Name,
            schema.DisplayName,
            schema.Owner,
            schema.Source,
            schema.ObserverType,
            schema.ObserverIdentifier,
            new Concepts.Sinks.SinkDefinition(
                schema.SinkConfigurationId,
                schema.SinkType,
                ExternalService: string.IsNullOrEmpty(schema.SinkExternalServiceJson) ? null : FromTarget(JsonSerializer.Deserialize<ExternalServiceTarget>(schema.SinkExternalServiceJson, _externalServiceJsonOptions)!))
            {
                Name = schema.SinkName ?? string.Empty
            },
            schema.Schemas.ToDictionary(kvp => (ReadModelGeneration)kvp.Key, kvp => JsonSchema.FromJson(kvp.Value)),
            ReadModelIndexesJson.Deserialize(schema.IndexesJson));

    static ExternalServiceTarget ToTarget(ExternalServiceSinkConfiguration configuration) =>
        new(
            configuration.Service.Value,
            configuration.Upsert,
            configuration.Remove,
            configuration.Read,
            (int)configuration.Replay,
            configuration.Then?.Select(_ => new ExternalServiceThen(_.Service.Value, _.Upsert, _.Remove, _.Read)).ToArray());

    static ExternalServiceSinkConfiguration FromTarget(ExternalServiceTarget target) =>
        new(
            target.Service,
            target.Upsert,
            target.Remove,
            target.Read,
            (ExternalServiceReplay)target.Replay,
            target.Then?.Select(_ => new ExternalServiceSinkTarget(_.Service, _.Upsert, _.Remove, _.Read)).ToArray());

    /// <summary>
    /// The persisted shape of the external-service target of a sink.
    /// </summary>
    /// <param name="Service">The name of the external service.</param>
    /// <param name="Upsert">The upsert operation.</param>
    /// <param name="Remove">The remove operation, if any.</param>
    /// <param name="Read">The read operation, if any.</param>
    /// <param name="Replay">The replay setting as its number.</param>
    /// <param name="Then">The further services written to after the first, if any.</param>
    sealed record ExternalServiceTarget(string Service, string Upsert, string? Remove, string? Read, int Replay, ExternalServiceThen[]? Then = null);

    /// <summary>
    /// The persisted shape of a further external service of a sink.
    /// </summary>
    /// <param name="Service">The name of the external service.</param>
    /// <param name="Upsert">The upsert operation.</param>
    /// <param name="Remove">The remove operation, if any.</param>
    /// <param name="Read">The read operation, if any.</param>
    sealed record ExternalServiceThen(string Service, string Upsert, string? Remove, string? Read);
}
