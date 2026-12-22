// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Events.Constraints;

/// <summary>
/// Represents a stamp identifying the content of one constraint definition.
/// </summary>
/// <param name="Value">The inner value.</param>
/// <remarks>Unlike <see cref="ConstraintsVersion"/> it does not change when another constraint changes.</remarks>
public record ConstraintDefinitionRevision(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Implicitly convert from a <see cref="string"/> to a <see cref="ConstraintDefinitionRevision"/>.
    /// </summary>
    /// <param name="value">Value to convert.</param>
    public static implicit operator ConstraintDefinitionRevision(string value) => new(value);
}
