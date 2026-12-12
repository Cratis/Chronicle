// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the name of a branch: the classifier saying what kind of work it holds, such as <c language="text">Simulation</c>.
/// </summary>
/// <param name="Value">The actual value.</param>
public record BranchName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Implicitly convert from a string to <see cref="BranchName"/>.
    /// </summary>
    /// <param name="value">The string to convert from.</param>
    public static implicit operator BranchName(string value) => new(value);
}
