// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Concepts.Projections.Definitions;

/// <summary>
/// Represents the definition from for a specific event.
/// </summary>
/// <param name="Properties">Properties and expressions for each property.</param>
/// <param name="Key">Key expression, represents the key to use for identifying the model instance.</param>
/// <param name="ParentKey">Optional parent key expression, typically used in child relationships for identifying parent read model.</param>
[Immutable]
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Projections.Definitions.FromDefinition")]
public record FromDefinition(
    IReadOnlyDictionary<PropertyPath, string> Properties,
    [Id(1)] PropertyExpression Key,
    [Id(2)] PropertyExpression? ParentKey)
{
    /// <summary>
    /// Gets properties and expressions for each property.
    /// </summary>
    [Id(0)]
    public IReadOnlyDictionary<PropertyPath, string> Properties { get; init => field = ImmutableDefinitions.Snapshot(value); } = ImmutableDefinitions.Snapshot(Properties);

    /// <summary>
    /// Gets whether this handler applies only to an existing, initialized read model instance.
    /// A miss is discarded permanently and never creates the instance.
    /// </summary>
    /// <remarks>Kernels that predate this flag ignore it and may create an instance on a miss.</remarks>
    [Id(3)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UpdateOnly { get; init; }
}
