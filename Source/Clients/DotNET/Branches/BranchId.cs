// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the identifier of a branch, supplied by the application and unique among the branches with the same name.
/// </summary>
/// <param name="Value">The actual value.</param>
public record BranchId(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Implicitly convert from a string to <see cref="BranchId"/>.
    /// </summary>
    /// <param name="value">The string to convert from.</param>
    public static implicit operator BranchId(string value) => new(value);

    /// <summary>
    /// Implicitly convert from a <see cref="Guid"/> to <see cref="BranchId"/>.
    /// </summary>
    /// <param name="value">The <see cref="Guid"/> to convert from.</param>
    public static implicit operator BranchId(Guid value) => new(value.ToString());
}
