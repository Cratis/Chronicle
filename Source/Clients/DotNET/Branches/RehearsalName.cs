// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the name of a rehearsal: a stage inside the production deployment with its own isolated data.
/// </summary>
/// <param name="Value">The actual value.</param>
/// <remarks>
/// Its absence means production, so <c language="text">Production</c> is never a rehearsal name, and neither is <c language="text">Main</c>.
/// A name starts with a letter and holds at most 32 letters, digits and dashes. Names are compared ignoring case.
/// </remarks>
public partial record RehearsalName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The pattern every rehearsal name must match.
    /// </summary>
    public const string Pattern = "^[A-Za-z][A-Za-z0-9-]{0,31}\\z";

    /// <summary>
    /// The names no rehearsal can have.
    /// </summary>
    public static readonly IReadOnlyCollection<string> ReservedNames = ["Production", "Main"];

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NameRegex { get; }

    /// <summary>
    /// Implicitly convert from a string to <see cref="RehearsalName"/>.
    /// </summary>
    /// <param name="value">The string to convert from.</param>
    public static implicit operator RehearsalName(string value) => new(value);

    /// <summary>
    /// Check whether a value is a valid rehearsal name.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns>True if it is valid, false if not.</returns>
    public static bool IsValid(string? value) =>
        !string.IsNullOrEmpty(value) &&
        NameRegex.IsMatch(value) &&
        !ReservedNames.Any(reserved => string.Equals(reserved, value, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Ensure a rehearsal name is valid.
    /// </summary>
    /// <param name="name">The <see cref="RehearsalName"/> to check.</param>
    /// <returns>The same name, for chaining.</returns>
    /// <exception cref="InvalidRehearsalName">The name is not valid.</exception>
    public static RehearsalName EnsureValid(RehearsalName name) =>
        IsValid(name?.Value) ? name! : throw new InvalidRehearsalName(name?.Value ?? string.Empty);
}
