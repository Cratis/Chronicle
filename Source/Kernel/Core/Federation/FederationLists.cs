// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation;

/// <summary>
/// Helpers for the lists of values a grant or a policy entry carries, such as audiences and event types.
/// </summary>
public static class FederationLists
{
    /// <summary>
    /// Normalize a list: drop blank values and duplicates, and order the rest, so equal lists compare equal.
    /// </summary>
    /// <param name="values">The values, or null when none were given.</param>
    /// <returns>The normalized list, empty when none were given.</returns>
    public static IReadOnlyList<string> Normalize(IEnumerable<string>? values) =>
        [.. (values ?? []).Where(_ => !string.IsNullOrWhiteSpace(_)).Select(_ => _.Trim()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
