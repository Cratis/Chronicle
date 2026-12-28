// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Concepts.Projections.Definitions;

/// <summary>
/// Represents the definition for a collection of property actions to perform for all events in the projection.
/// </summary>
/// <param name="Properties">Properties and expressions for each property.</param>
/// <param name="IncludeChildren">Include event types from child projections.</param>
[Immutable]
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Projections.Definitions.FromEveryDefinition")]
public record FromEveryDefinition(IReadOnlyDictionary<PropertyPath, string> Properties, [Id(1)] bool IncludeChildren)
{
    /// <summary>
    /// Gets properties and expressions for each property.
    /// </summary>
    [Id(0)]
    public IReadOnlyDictionary<PropertyPath, string> Properties { get; init => field = ImmutableDefinitions.Snapshot(value); } = ImmutableDefinitions.Snapshot(Properties);

    /// <summary>
    /// Gets or sets whether properties should be auto-mapped from events.
    /// </summary>
    [Id(2)]
    public AutoMap AutoMap { get; init; } = AutoMap.Inherit;

    /// <summary>
    /// Gets or sets the key the projection folds every event into.
    /// </summary>
    /// <remarks>
    /// An event type a projection subscribes to explicitly carries its key on its own <see cref="FromDefinition"/>,
    /// but one reached by subscribing to every event has no such definition to carry it - the whole point being
    /// that the event type need not have existed when the projection was declared. Without a key here the only
    /// answer available is the event source id, which ties such a projection to counting per stream and makes
    /// aggregating by anything else - an event type, a namespace, a tenant - impossible to express.
    /// <para>
    /// Defaults to the event source id, so a definition written before this existed, or by a client that does not
    /// know about it, keys exactly as it did.
    /// </para>
    /// </remarks>
    [Id(3)]
    public PropertyExpression Key { get; init; } = WellKnownExpressions.EventSourceId;

    /// <summary>
    /// Gets or sets whether a root join-only event that matches no read model applies only the every-event mappings,
    /// keyed by <see cref="Key"/>, instead of being dropped.
    /// </summary>
    /// <remarks>
    /// Only meaningful for a root projection that subscribes to all events. Off by default, and omitted from the
    /// serialized definition when off so that the definition digest and fingerprint are unchanged.
    /// </remarks>
    [Id(4)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UnmatchedJoinFallback { get; init; }
}
