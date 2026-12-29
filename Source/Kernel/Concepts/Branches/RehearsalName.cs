// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the name of a rehearsal: a stage inside the production deployment with its own isolated data.
/// </summary>
/// <param name="Value">The actual value.</param>
/// <remarks>
/// A rehearsal is declared by the application and is a special kind of branch. Its absence means production, so
/// <c language="text">Production</c> is never a rehearsal name, and neither is <c language="text">Main</c>, which is what a branch's origin is called
/// when it is production. Names are compared case-insensitively and are lowercased wherever they become part of a
/// physical name.
/// </remarks>
public partial record RehearsalName(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The maximum number of characters in a rehearsal name.
    /// </summary>
    public const int MaximumLength = 32;

    /// <summary>
    /// The pattern every rehearsal name must match.
    /// </summary>
    public const string Pattern = "^[A-Za-z][A-Za-z0-9-]{0,31}\\z";

    /// <summary>
    /// The names no rehearsal can have.
    /// </summary>
    public static readonly IReadOnlyCollection<string> ReservedNames = ["Production", BranchOrigin.MainName];

    /// <summary>
    /// Gets the name as it appears in physical names: lowercased.
    /// </summary>
    public string Physical => Value.ToLowerInvariant();

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NameRegex { get; }

    /// <summary>
    /// Implicitly convert from a string to <see cref="RehearsalName"/>.
    /// </summary>
    /// <param name="value">The string to convert from.</param>
    public static implicit operator RehearsalName(string value) => new(value);

    /// <summary>
    /// Gets why a value is not a valid rehearsal name, if it is not.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns>The reason the value is invalid, or <see langword="null"/> when it is valid.</returns>
    public static string? GetInvalidReason(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "a rehearsal name cannot be empty";
        }

        if (!NameRegex.IsMatch(value))
        {
            return $"it must start with a letter and contain only letters, digits and '-', at most {MaximumLength} characters";
        }

        return ReservedNames.Any(reserved => string.Equals(reserved, value, StringComparison.OrdinalIgnoreCase))
            ? $"'{value}' is reserved"
            : null;
    }

    /// <summary>
    /// Check whether a value is a valid rehearsal name.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns>True if it is valid, false if not.</returns>
    public static bool IsValid(string? value) => GetInvalidReason(value) is null;

    /// <summary>
    /// Ensure a rehearsal name is valid.
    /// </summary>
    /// <param name="name">The <see cref="RehearsalName"/> to check.</param>
    /// <returns>The same name, for chaining.</returns>
    /// <exception cref="InvalidRehearsalName">The name is not valid.</exception>
    public static RehearsalName EnsureValid(RehearsalName name)
    {
        var reason = GetInvalidReason(name?.Value);
        return reason is null ? name! : throw new InvalidRehearsalName(name?.Value ?? string.Empty, reason);
    }

    /// <summary>
    /// Check whether this name is the same rehearsal as another, ignoring case.
    /// </summary>
    /// <param name="other">The other <see cref="RehearsalName"/>.</param>
    /// <returns>True if they name the same rehearsal.</returns>
    public bool IsSameAs(RehearsalName? other) => other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);
}
