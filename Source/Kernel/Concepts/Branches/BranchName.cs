// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the name of a branch: the classifier saying what kind of work it holds, such as <c language="text">Simulation</c>.
/// </summary>
/// <param name="Value">The actual value.</param>
/// <remarks>
/// Several branches can share a name; together with the <see cref="BranchId"/> supplied by the application the name
/// identifies one branch. For a rehearsal the name is the rehearsal name.
/// </remarks>
public record BranchName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The maximum number of characters in a branch name.
    /// </summary>
    public const int MaximumLength = 100;

    /// <summary>
    /// Implicitly convert from a string to <see cref="BranchName"/>.
    /// </summary>
    /// <param name="value">The string to convert from.</param>
    public static implicit operator BranchName(string value) => new(value);

    /// <summary>
    /// Implicitly convert from a <see cref="RehearsalName"/> to its <see cref="BranchName"/>.
    /// </summary>
    /// <param name="rehearsal">The rehearsal to convert from.</param>
    public static implicit operator BranchName(RehearsalName rehearsal) => new(rehearsal.Value);

    /// <summary>
    /// Ensure a branch name is usable.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/> to check.</param>
    /// <returns>The same name, for chaining.</returns>
    /// <exception cref="InvalidBranchIdentity">The name is empty, too long or contains control characters.</exception>
    public static BranchName EnsureValid(BranchName name)
    {
        var reason = BranchIdentityRules.GetInvalidReason(name?.Value, MaximumLength);
        return reason is null ? name! : throw new InvalidBranchIdentity("name", name?.Value ?? string.Empty, reason);
    }
}
