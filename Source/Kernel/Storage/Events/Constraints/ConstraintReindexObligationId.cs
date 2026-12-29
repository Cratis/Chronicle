// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Represents the unique identifier of a <see cref="ConstraintReindexObligation"/>.
/// </summary>
/// <param name="Value">The unique identifier.</param>
public record ConstraintReindexObligationId(Guid Value) : ConceptAs<Guid>(Value)
{
    /// <summary>
    /// Implicitly convert from a <see cref="Guid"/> to a <see cref="ConstraintReindexObligationId"/>.
    /// </summary>
    /// <param name="value">The <see cref="Guid"/> value.</param>
    public static implicit operator ConstraintReindexObligationId(Guid value) => new(value);

    /// <summary>
    /// Creates a new <see cref="ConstraintReindexObligationId"/> with a unique value.
    /// </summary>
    /// <returns>A new <see cref="ConstraintReindexObligationId"/>.</returns>
    public static ConstraintReindexObligationId New() => new(Guid.NewGuid());
}
