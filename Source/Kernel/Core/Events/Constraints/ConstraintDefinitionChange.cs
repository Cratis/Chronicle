// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents a change for a specific constraint definition.
/// </summary>
/// <param name="Name">The name of the changed constraint.</param>
/// <param name="RequiresReindex">Whether the change requires reindexing.</param>
/// <param name="ChangeTypes">The specific change types.</param>
/// <param name="Revision">The revision of the definition to rebuild for, or null when it is not known.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Events.Constraints.ConstraintDefinitionChange")]
public record ConstraintDefinitionChange(
    [Id(0)] ConstraintName Name,
    [Id(1)] bool RequiresReindex,
    [Id(2)] IReadOnlyCollection<ConstraintChangeType> ChangeTypes,
    [Id(3)] ConstraintDefinitionRevision? Revision = null);
