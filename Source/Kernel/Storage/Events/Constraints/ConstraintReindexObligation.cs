// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Represents constraint indexes that must be rebuilt, and for which no rebuild is known to have been started.
/// </summary>
/// <param name="Id">The <see cref="ConstraintReindexObligationId"/> of the obligation.</param>
/// <param name="Constraints">The names of the constraints that must be rebuilt.</param>
/// <param name="Previous">The definitions the constraints had before they changed. A constraint without one is rebuilt wherever it applies.</param>
/// <param name="Covered">The indexes that no longer need a rebuild to be started for this obligation.</param>
/// <param name="Created">When the obligation was created.</param>
public record ConstraintReindexObligation(
    ConstraintReindexObligationId Id,
    IReadOnlyCollection<ConstraintName> Constraints,
    IReadOnlyCollection<IConstraintDefinition> Previous,
    IReadOnlyCollection<ConstraintIndexTarget> Covered,
    DateTimeOffset Created);
