// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The rules shared by branch names and identifiers.
/// </summary>
static class BranchIdentityRules
{
    /// <summary>
    /// Gets why a value cannot be used as a branch name or identifier, if it cannot.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <param name="maximumLength">The maximum number of characters.</param>
    /// <returns>The reason, or <see langword="null"/> when the value is usable.</returns>
    public static string? GetInvalidReason(string? value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "it cannot be empty";
        }

        if (value.Length > maximumLength)
        {
            return $"it is {value.Length} characters long and at most {maximumLength} are allowed";
        }

        return value.Any(char.IsControl) ? "it cannot contain control characters" : null;
    }
}
