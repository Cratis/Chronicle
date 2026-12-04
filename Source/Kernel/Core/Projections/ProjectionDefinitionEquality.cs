// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Projections.Json;
using Cratis.Chronicle.Projections.Engine;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Compares two <see cref="ProjectionDefinition"/> instances without losing any member.
/// </summary>
/// <remarks>
/// Unlike the definition digest this includes registration metadata and keeps ordering, and event-type dictionary keys keep their tombstone flag.
/// Any serialization failure or difference reports the definitions as different, so callers fall toward writing.
/// </remarks>
internal static class ProjectionDefinitionEquality
{
    static readonly JsonSerializerOptions _options = CreateOptions();

    /// <summary>
    /// Determines whether two definitions are identical in every member.
    /// </summary>
    /// <param name="first">The first <see cref="ProjectionDefinition"/>.</param>
    /// <param name="second">The second <see cref="ProjectionDefinition"/>.</param>
    /// <returns>True when identical; false when different or when they could not be compared.</returns>
    internal static bool AreIdentical(ProjectionDefinition first, ProjectionDefinition second)
    {
        try
        {
            // Member, dictionary and array order are kept: property mappers run in declaration order, so a reorder can change the output.
            var firstNode = JsonSerializer.SerializeToNode(first, _options);
            var secondNode = JsonSerializer.SerializeToNode(second, _options);

            // JSON text replaces a lone surrogate with U+FFFD, so distinct malformed strings would compare equal.
            return IsWellFormed(firstNode)
                && IsWellFormed(secondNode)
                && string.Equals(firstNode?.ToJsonString(), secondNode?.ToJsonString(), StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return false;
        }
    }

    static bool IsWellFormed(JsonNode? node) => node switch
    {
        JsonObject obj => obj.All(_ => string.IsNullOrEmpty(_.Key) || _.Key.IsWellFormedUnicode()) && obj.All(_ => IsWellFormed(_.Value)),
        JsonArray array => array.All(IsWellFormed),
        JsonValue value => !value.TryGetValue<string>(out var text) || text.IsWellFormedUnicode(),
        _ => true
    };

    static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions();
        foreach (var converter in ProjectionFactory.FingerprintOptions.Converters.Where(_ => !IsEventTypeDictionary(_)))
        {
            options.Converters.Add(converter);
        }

        options.Converters.Add(new TombstoneAwareConverter<FromDefinition>());
        options.Converters.Add(new TombstoneAwareConverter<JoinDefinition>());
        options.Converters.Add(new TombstoneAwareConverter<RemovedWithDefinition>());
        options.Converters.Add(new TombstoneAwareConverter<RemovedWithJoinDefinition>());
        return options;
    }

    static bool IsEventTypeDictionary(JsonConverter converter) =>
        converter.Type is { IsGenericType: true } type
        && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)
        && type.GetGenericArguments()[0] == typeof(EventType);

    sealed class TombstoneAwareConverter<TDefinition> : ReadOnlyDictionaryJsonConverter<EventType, TDefinition>
    {
        protected override EventType GetKeyFromString(string key) => EventType.Parse(key);

        protected override string GetKeyString(EventType key) => key.Tombstone ? $"{key}+tombstone" : key.ToString();
    }
}
