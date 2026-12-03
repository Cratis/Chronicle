// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Describes append constraint violations without exposing offending values.
/// </summary>
internal static class AppendViolationDescription
{
    /// <summary>
    /// Describes the violations as a suffix for an append failure message.
    /// </summary>
    /// <param name="appendResult">The result of the append.</param>
    /// <returns>The description prefixed with a colon and a space, or an empty string if there were no violations.</returns>
    internal static string DescribeViolations(AppendResult appendResult)
    {
        const int maxViolations = 5;
        var violations = appendResult.ConstraintViolations.ToArray();
        if (violations.Length == 0)
        {
            return string.Empty;
        }

        // Only schema violations carry their message: it holds the path and kind, never values. Other constraint
        // messages (such as unique) may contain the offending values and stay out of the failure text.
        var described = violations.Take(maxViolations).Select(_ => _.ConstraintType == ConstraintType.Schema
            ? $"{_.ConstraintType} '{_.ConstraintName.Value}' ({_.Message.Value})"
            : $"{_.ConstraintType} '{_.ConstraintName.Value}'");
        var more = violations.Length > maxViolations ? $" and {violations.Length - maxViolations} more" : string.Empty;
        return $": {string.Join(", ", described)}{more}";
    }
}
