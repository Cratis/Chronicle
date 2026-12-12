// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents what a branch was forked from: main (production) or a rehearsal.
/// </summary>
/// <param name="Value">The actual value: <see cref="MainName"/> or the name of the rehearsal.</param>
/// <remarks>
/// <c language="text">Main</c> can never be a rehearsal name, so the two cannot be confused. A branch cannot be the origin of another
/// branch, and a rehearsal is always forked from main.
/// </remarks>
public record BranchOrigin(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The value for main.
    /// </summary>
    public const string MainName = "Main";

    /// <summary>
    /// The origin that is main, production.
    /// </summary>
    public static readonly BranchOrigin Main = new(MainName);

    /// <summary>
    /// Gets a value indicating whether the origin is main.
    /// </summary>
    public bool IsMain => string.Equals(Value, MainName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the rehearsal the origin is, or <see langword="null"/> when the origin is main.
    /// </summary>
    public RehearsalName? Rehearsal => IsMain ? null : new RehearsalName(Value);

    /// <summary>
    /// Implicitly convert from a string to <see cref="BranchOrigin"/>.
    /// </summary>
    /// <param name="value">The string to convert from.</param>
    public static implicit operator BranchOrigin(string value) => new(value);

    /// <summary>
    /// Implicitly convert from a <see cref="RehearsalName"/> to <see cref="BranchOrigin"/>.
    /// </summary>
    /// <param name="rehearsal">The rehearsal to convert from.</param>
    public static implicit operator BranchOrigin(RehearsalName rehearsal) => new(rehearsal.Value);

    /// <summary>
    /// Get the origin for an optional rehearsal: the rehearsal, or main when there is none.
    /// </summary>
    /// <param name="rehearsal">The optional <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="BranchOrigin"/>.</returns>
    public static BranchOrigin From(RehearsalName? rehearsal) => rehearsal is null ? Main : new(rehearsal.Value);
}
