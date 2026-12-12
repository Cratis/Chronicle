// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the identifier of a branch, supplied by the application and unique among the branches with the same
/// <see cref="BranchName"/>.
/// </summary>
/// <param name="Value">The actual value.</param>
/// <remarks>
/// The application keeps the identifier so it can get the same branch back later. For a rehearsal the identifier is the
/// lowercased rehearsal name.
/// </remarks>
public record BranchId(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The maximum number of characters in a branch identifier.
    /// </summary>
    public const int MaximumLength = 200;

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

    /// <summary>
    /// Get the identifier a rehearsal has in the catalog.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="BranchId"/>.</returns>
    public static BranchId ForRehearsal(RehearsalName rehearsal) => new(rehearsal.Physical);

    /// <summary>
    /// Ensure a branch identifier is usable.
    /// </summary>
    /// <param name="id">The <see cref="BranchId"/> to check.</param>
    /// <returns>The same identifier, for chaining.</returns>
    /// <exception cref="InvalidBranchIdentity">The identifier is empty, too long or contains control characters.</exception>
    public static BranchId EnsureValid(BranchId id)
    {
        var reason = BranchIdentityRules.GetInvalidReason(id?.Value, MaximumLength);
        return reason is null ? id! : throw new InvalidBranchIdentity("identifier", id?.Value ?? string.Empty, reason);
    }
}
